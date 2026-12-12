using System.Data;
using Microsoft.Data.SqlClient;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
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
        // Produsele comenzii se trimit intr-un singur apel, ca parametru de tip tabel
        // (dbo.ItemComandaType). Procedura le insereaza intr-o tranzactie impreuna cu comanda.
        var items = new DataTable();
        items.Columns.Add("IdPreparat", typeof(int));
        items.Columns.Add("IdMeniu", typeof(int));
        items.Columns.Add("Cantitate", typeof(int));
        foreach (var item in order.Items)
        {
            items.Rows.Add(DbValue(item.DishId), DbValue(item.MenuId), item.Quantity);
        }

        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "PlaseazaComanda");
        command.Parameters.Add(new SqlParameter("@idUtilizator", order.UserId));
        command.Parameters.Add(new SqlParameter("@idAdresaLivrare", DbValue(order.AddressId)));
        command.Parameters.Add(new SqlParameter("@codComanda", order.Code));
        command.Parameters.Add(new SqlParameter("@oraEstimataLivrare", DbValue(order.EstimatedDelivery)));
        command.Parameters.Add(new SqlParameter("@costMancare", order.FoodCost));
        command.Parameters.Add(new SqlParameter("@costTransport", order.DeliveryCost));
        command.Parameters.Add(new SqlParameter("@discount", order.Discount));
        command.Parameters.Add(TableParameter("@itemeComanda", "dbo.ItemComandaType", items));
        var idParam = OutputInt("@idComanda");
        command.Parameters.Add(idParam);
        command.Parameters.Add(new SqlParameter("@idPlataStripe", DbValue(order.PaymentId)));

        await command.ExecuteNonQueryAsync();
        return (int)idParam.Value;
    }

    public async Task<Order?> GetByIdAsync(int orderId)
    {
        var orders = await QueryOrdersAsync("GetComandaById", new SqlParameter("@idComanda", orderId));
        return orders.FirstOrDefault();
    }

    public Task<List<Order>> GetForCustomerAsync(int userId) =>
        QueryOrdersAsync("GetComenziClient",
            new SqlParameter("@idUtilizator", userId),
            new SqlParameter("@doarActive", SqlDbType.Bit) { Value = false });

    public Task<List<Order>> GetAllAsync(bool activeOnly) =>
        QueryOrdersAsync("GetComenziManager",
            new SqlParameter("@doarActive", SqlDbType.Bit) { Value = activeOnly });

    public Task<List<Order>> GetOutForDeliveryAsync() =>
        QueryOrdersAsync("GetComenziLivrator");

    public async Task UpdateStatusAsync(int orderId, OrderStatus status)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "UpdateStareComanda");
        command.Parameters.Add(new SqlParameter("@idComanda", orderId));
        command.Parameters.Add(new SqlParameter("@nouaStare", DbEnumMapper.ToDb(status)));
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int?> GetOrderIdByPaymentAsync(string paymentId)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetIdComandaByPlata");
        command.Parameters.Add(new SqlParameter("@idPlataStripe", paymentId));
        var result = await command.ExecuteScalarAsync();
        return result is int id ? id : null;
    }

    public async Task<int> CountRecentOrdersAsync(int userId, int days)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = Procedure(connection, "GetNrComenziClientInInterval");
        command.Parameters.Add(new SqlParameter("@idUtilizator", userId));
        command.Parameters.Add(new SqlParameter("@zile", days));
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    /// <summary>
    /// Procedurile de comenzi intorc doua seturi de rezultate: antetele comenzilor,
    /// apoi produsele lor. Le legam prin IdComanda folosind un Dictionary
    /// (cautare in O(1) in loc de a parcurge lista de comenzi pentru fiecare produs).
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
                Id = reader.GetInt32(reader.GetOrdinal("IdComanda")),
                Code = reader.GetString(reader.GetOrdinal("CodComanda")),
                UserId = reader.GetInt32(reader.GetOrdinal("IdUtilizator")),
                AddressId = reader.GetNullableInt("IdAdresaLivrare"),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("DataComanda")),
                EstimatedDelivery = reader.GetNullableDateTime("OraEstimataLivrare"),
                FoodCost = reader.GetDecimal(reader.GetOrdinal("CostMancare")),
                DeliveryCost = reader.GetDecimal(reader.GetOrdinal("CostTransport")),
                Discount = reader.GetDecimal(reader.GetOrdinal("Discount")),
                Status = DbEnumMapper.ToOrderStatus(reader.GetString(reader.GetOrdinal("Stare"))),
                PaymentId = reader.GetNullableString("IdPlataStripe"),
                CustomerLastName = reader.GetString(reader.GetOrdinal("NumeClient")),
                CustomerFirstName = reader.GetString(reader.GetOrdinal("PrenumeClient")),
                CustomerPhone = reader.GetNullableString("TelefonClient"),
                DeliveryAddress = reader.GetString(reader.GetOrdinal("AdresaLivrareCompleta"))
            };
            orders.Add(order);
            byId[order.Id] = order;
        }

        if (await reader.NextResultAsync())
        {
            while (await reader.ReadAsync())
            {
                int orderId = reader.GetInt32(reader.GetOrdinal("IdComanda"));
                if (!byId.TryGetValue(orderId, out var order))
                    continue;

                var menuId = reader.GetNullableInt("IdMeniu");
                order.Items.Add(new OrderItem
                {
                    Id = reader.GetInt32(reader.GetOrdinal("IdItemComanda")),
                    OrderId = orderId,
                    DishId = reader.GetNullableInt("IdPreparat"),
                    MenuId = menuId,
                    Quantity = reader.GetInt32(reader.GetOrdinal("Cantitate")),
                    Name = (menuId.HasValue
                        ? reader.GetNullableString("DenumireMeniu")
                        : reader.GetNullableString("DenumirePreparat")) ?? "Produs indisponibil"
                });
            }
        }

        return orders;
    }
}
