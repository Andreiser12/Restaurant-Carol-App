using System.Data;
using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
using RestaurantCarol.Domain.Exceptions;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Gateway.Mapping;
using RestaurantCarol.Persistence;

namespace RestaurantCarol.Gateway.Repositories;

public class OrderRepository : BaseRepository, IOrderRepository
{
    public OrderRepository(RestaurantCarolDbContext context) : base(context)
    {
    }

    public async Task<int> PlaceOrderAsync(Order order)
    {
        // The order items are sent in a single call, as a table-valued parameter
        // (dbo.OrderItemType). The procedure inserts them in one transaction together with the order.
        var items = new DataTable();
        items.Columns.Add("DishId", typeof(int));
        items.Columns.Add("Quantity", typeof(int));
        foreach (var item in order.Items)
        {
            items.Rows.Add(item.DishId, item.Quantity);
        }

        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "PlaceOrder");
        command.Parameters.Add(new SqlParameter("@userId", order.UserId));
        command.Parameters.Add(new SqlParameter("@deliveryAddressId", DbValue(order.AddressId)));
        command.Parameters.Add(new SqlParameter("@orderCode", order.Code));
        command.Parameters.Add(new SqlParameter("@estimatedDelivery", DbValue(order.EstimatedDelivery)));
        command.Parameters.Add(new SqlParameter("@foodCost", order.FoodCost));
        command.Parameters.Add(new SqlParameter("@deliveryCost", order.DeliveryCost));
        command.Parameters.Add(new SqlParameter("@discount", order.Discount));
        command.Parameters.Add(TableParameter("@orderItems", "dbo.OrderItemType", items));
        var idParam = OutputInt("@orderId");
        command.Parameters.Add(idParam);
        command.Parameters.Add(new SqlParameter("@stripePaymentId", DbValue(order.PaymentId)));
        command.Parameters.Add(new SqlParameter("@pointsRedeemed", order.PointsRedeemed));

        await TranslateErrorsAsync(() => command.ExecuteNonQueryAsync(), TranslatePlaceOrderError);
        return (int)idParam.Value;
    }

    /// <summary>
    /// Out of stock / empty order: the procedure's own message reaches the customer.
    /// A unique index violation means the same online payment was saved already (two simultaneous
    /// confirmations hit the unique index on StripePaymentId): DuplicateEntryException, which is NOT a
    /// bad request, so the caller looks up the existing order instead of refunding the payment.
    /// </summary>
    private static Exception? TranslatePlaceOrderError(SqlException ex) => ex.Number switch
    {
        SqlErrorCodes.InsufficientStock or SqlErrorCodes.EmptyOrder or SqlErrorCodes.NotEnoughPoints =>
            new ValidationBadRequestException(ex.Message),
        SqlErrorCodes.AddressNotOwned => new ValidationBadRequestException("The selected delivery address does not exist."),
        SqlErrorCodes.UniqueIndexViolation or SqlErrorCodes.UniqueConstraintViolation =>
            new DuplicateEntryException("This order has already been saved.", ex),
        _ => null
    };

    public async Task<Order?> GetByIdAsync(int orderId)
    {
        var orders = await QueryOrdersAsync("GetOrderById", new SqlParameter("@orderId", orderId));
        return orders.FirstOrDefault();
    }

    public Task<List<Order>> GetForCustomerAsync(int userId) =>
        QueryOrdersAsync("GetCustomerOrders",
            new SqlParameter("@userId", userId),
            new SqlParameter("@activeOnly", SqlDbType.Bit) { Value = false });

    public Task<List<Order>> GetAllAsync(bool activeOnly) =>
        QueryOrdersAsync("GetManagerOrders",
            new SqlParameter("@activeOnly", SqlDbType.Bit) { Value = activeOnly });

    public Task<List<Order>> GetOutForDeliveryAsync() =>
        QueryOrdersAsync("GetDeliveryOrders");

    public async Task UpdateStatusAsync(int orderId, OrderStatus status)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "UpdateOrderStatus");
        command.Parameters.Add(new SqlParameter("@orderId", orderId));
        command.Parameters.Add(new SqlParameter("@newStatus", DbEnumMapper.ToDb(status)));
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int?> GetOrderIdByPaymentAsync(string paymentId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetOrderIdByPayment");
        command.Parameters.Add(new SqlParameter("@stripePaymentId", paymentId));
        var result = await command.ExecuteScalarAsync();
        return result is int id ? id : null;
    }

    public async Task<int> CountRecentOrdersAsync(int userId, int days)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetCustomerOrderCountInInterval");
        command.Parameters.Add(new SqlParameter("@userId", userId));
        command.Parameters.Add(new SqlParameter("@days", days));
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async Task<int> GetPointsAsync(int userId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetPointsByUser");
        command.Parameters.Add(new SqlParameter("@userId", userId));
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    /// <summary>
    /// The order procedures return two result sets: the order headers,
    /// then their items. They are linked by OrderId using a Dictionary
    /// (O(1) lookup instead of walking the order list for every item).
    /// </summary>
    private async Task<List<Order>> QueryOrdersAsync(string procedureName, params SqlParameter[] parameters)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, procedureName);
        command.Parameters.AddRange(parameters);

        var orders = new List<Order>();
        var byId = new Dictionary<int, Order>();

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var order = new Order
            {
                Id = reader.GetInt32(reader.GetOrdinal("OrderId")),
                Code = reader.GetString(reader.GetOrdinal("OrderCode")),
                UserId = reader.GetInt32(reader.GetOrdinal("UserId")),
                AddressId = reader.GetNullableInt("DeliveryAddressId"),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("OrderDate")),
                EstimatedDelivery = reader.GetNullableDateTime("EstimatedDelivery"),
                FoodCost = reader.GetDecimal(reader.GetOrdinal("FoodCost")),
                DeliveryCost = reader.GetDecimal(reader.GetOrdinal("DeliveryCost")),
                Discount = reader.GetDecimal(reader.GetOrdinal("Discount")),
                PointsRedeemed = reader.GetInt32(reader.GetOrdinal("PointsRedeemed")),
                Status = DbEnumMapper.ToOrderStatus(reader.GetString(reader.GetOrdinal("Status"))),
                PaymentId = reader.GetNullableString("StripePaymentId"),
                CustomerLastName = reader.GetString(reader.GetOrdinal("CustomerLastName")),
                CustomerFirstName = reader.GetString(reader.GetOrdinal("CustomerFirstName")),
                CustomerPhone = reader.GetNullableString("CustomerPhone"),
                DeliveryAddress = reader.GetString(reader.GetOrdinal("FullDeliveryAddress"))
            };
            orders.Add(order);
            byId[order.Id] = order;
        }

        if (await reader.NextResultAsync())
        {
            while (await reader.ReadAsync())
            {
                int orderId = reader.GetInt32(reader.GetOrdinal("OrderId"));
                if (!byId.TryGetValue(orderId, out var order))
                    continue;

                order.Items.Add(new OrderItem
                {
                    Id = reader.GetInt32(reader.GetOrdinal("OrderItemId")),
                    OrderId = orderId,
                    DishId = reader.GetInt32(reader.GetOrdinal("DishId")),
                    Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                    Name = reader.GetNullableString("DishName") ?? "Unavailable item"
                });
            }
        }

        return orders;
    }
}
