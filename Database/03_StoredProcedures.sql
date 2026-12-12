-- =====================================================================
-- Script 03: Views and stored procedures
-- Used by the web API.
-- All use CREATE OR ALTER, so the script can be run several times.
--
-- Custom error codes (THROW):
--   51000 - insufficient stock
--   51003 - the delivery address does not belong to the user
--   51004 - the address does not exist or does not belong to the user
--   52001 - the dish does not exist
--   52002 - the dish appears in orders and cannot be deleted
--   52003 - the dish is part of a menu and cannot be deleted
-- =====================================================================

USE RestaurantCarol;
GO

-- The filtered index UX_DeliveryAddress_Default requires QUOTED_IDENTIFIER and ANSI_NULLS = ON,
-- both when it is created and in the procedures that write to DeliveryAddress (the setting is stored
-- when a procedure is created). SSMS has them ON by default, but sqlcmd starts with
-- QUOTED_IDENTIFIER OFF, so they are set explicitly for the script to work everywhere.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

-- =====================================================================
-- VIEWS
-- =====================================================================

-- Loyalty points are COMPUTED from orders (not stored => 3NF):
-- 1 point for every 10 RON of each non-cancelled order total.
CREATE OR ALTER VIEW dbo.LoyaltyPoints
AS
    SELECT
        c.UserId,
        CAST(SUM(FLOOR((c.FoodCost + c.DeliveryCost - c.Discount) / 10)) AS INT) AS Points
    FROM dbo.CustomerOrder c
    WHERE c.Status <> N'Cancelled'
    GROUP BY c.UserId;
GO

-- The dish together with its first photo and the list of allergens ("1,3,8").
CREATE OR ALTER VIEW dbo.DishDetails
AS
    SELECT
        p.DishId, p.Name, p.Price, p.PortionSize, p.StockQuantity,
        p.Description, p.Calories, p.Fat, p.Carbohydrates, p.Protein, p.Salt,
        p.CategoryId,
        c.Name AS CategoryName,
        (SELECT TOP 1 f.FilePath
           FROM dbo.Photo f
          WHERE f.DishId = p.DishId
          ORDER BY f.PhotoId) AS FirstPhotoPath,
        (SELECT STRING_AGG(CAST(pa.AllergenId AS NVARCHAR(10)), N',')
                WITHIN GROUP (ORDER BY pa.AllergenId)
           FROM dbo.DishAllergen pa
          WHERE pa.DishId = p.DishId) AS AllergenIds
    FROM dbo.Dish p
    INNER JOIN dbo.Category c ON c.CategoryId = p.CategoryId;
GO

-- The order header together with the customer's data and address.
CREATE OR ALTER VIEW dbo.OrderDetails
AS
    SELECT
        c.OrderId, c.OrderCode, c.UserId, c.DeliveryAddressId,
        c.OrderDate, c.EstimatedDelivery,
        c.FoodCost, c.DeliveryCost, c.Discount, c.Status, c.StripePaymentId,
        u.LastName    AS CustomerLastName,
        u.FirstName AS CustomerFirstName,
        u.Phone AS CustomerPhone,
        ISNULL(a.Address, N'Unknown address') AS FullDeliveryAddress
    FROM dbo.CustomerOrder c
    INNER JOIN dbo.AppUser u ON u.UserId = c.UserId
    LEFT JOIN dbo.DeliveryAddress a ON a.AddressId = c.DeliveryAddressId;
GO

-- The rows of an order (dish OR menu).
CREATE OR ALTER VIEW dbo.OrderItemDetails
AS
    SELECT
        ic.OrderItemId, ic.OrderId, ic.DishId, ic.MenuId, ic.Quantity,
        p.Name AS DishName,
        m.Name AS MenuName
    FROM dbo.OrderItem ic
    LEFT JOIN dbo.Dish p ON p.DishId = ic.DishId
    LEFT JOIN dbo.Menu m ON m.MenuId = ic.MenuId;
GO

-- =====================================================================
-- USERS
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.CheckEmailExists
    @email NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.AppUser WHERE Email = @email)
        SELECT 1 AS AlreadyExists;
    ELSE
        SELECT 0 AS AlreadyExists;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddUser
    @lastName         NVARCHAR(100),
    @firstName      NVARCHAR(100),
    @email        NVARCHAR(200),
    @phone      NVARCHAR(20),
    @passwordHash   NVARCHAR(500),
    @role          NVARCHAR(20),
    @userId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.AppUser (LastName, FirstName, Email, Phone, PasswordHash, Role)
    VALUES (@lastName, @firstName, @email, @phone, @passwordHash, @role);

    SET @userId = SCOPE_IDENTITY();
END
GO

CREATE OR ALTER PROCEDURE dbo.GetUserByEmail
    @email NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.UserId, u.LastName, u.FirstName, u.Email, u.Phone, u.PasswordHash, u.Role,
           ISNULL(pf.Points, 0) AS Points
    FROM dbo.AppUser u
    LEFT JOIN dbo.LoyaltyPoints pf ON pf.UserId = u.UserId
    WHERE u.Email = @email;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetUserById
    @userId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.UserId, u.LastName, u.FirstName, u.Email, u.Phone, u.PasswordHash, u.Role,
           ISNULL(pf.Points, 0) AS Points
    FROM dbo.AppUser u
    LEFT JOIN dbo.LoyaltyPoints pf ON pf.UserId = u.UserId
    WHERE u.UserId = @userId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetPointsByUser
    @userId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ISNULL((SELECT Points FROM dbo.LoyaltyPoints WHERE UserId = @userId), 0) AS Points;
END
GO

-- =====================================================================
-- CATEGORIES
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAllCategories
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryId, Name, Type
    FROM dbo.Category
    ORDER BY CategoryId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetCategoriesByType
    @type NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CategoryId, Name, Type
    FROM dbo.Category
    WHERE Type = @type
    ORDER BY CategoryId;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddCategory
    @name    NVARCHAR(100),
    @type         NVARCHAR(20),
    @categoryId INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.Category (Name, Type) VALUES (@name, @type);
    SET @categoryId = SCOPE_IDENTITY();
END
GO

CREATE OR ALTER PROCEDURE dbo.ModifyCategory
    @categoryId INT,
    @name    NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Category SET Name = @name WHERE CategoryId = @categoryId;
END
GO

CREATE OR ALTER PROCEDURE dbo.DeleteCategory
    @categoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.Category WHERE CategoryId = @categoryId;
END
GO

-- =====================================================================
-- ALLERGENS
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAllAllergens
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AllergenId, Name FROM dbo.Allergen ORDER BY AllergenId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetAllergensByDish
    @dishId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.AllergenId, a.Name
    FROM dbo.Allergen a
    INNER JOIN dbo.DishAllergen pa ON pa.AllergenId = a.AllergenId
    WHERE pa.DishId = @dishId
    ORDER BY a.AllergenId;
END
GO

-- =====================================================================
-- DISHES
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAllDishes
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.DishDetails ORDER BY CategoryId, Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetDishesByCategory
    @categoryId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.DishDetails WHERE CategoryId = @categoryId ORDER BY Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetDishById
    @dishId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.DishDetails WHERE DishId = @dishId;
END
GO

-- The most ordered dishes (number of portions), from non-cancelled orders.
-- Portions ordered as part of menus are counted too.
CREATE OR ALTER PROCEDURE dbo.GetTopPopularDishes
    @top INT = 3
AS
BEGIN
    SET NOCOUNT ON;

    WITH Portions AS (
        SELECT ic.DishId, ic.Quantity AS PortionCount
        FROM dbo.OrderItem ic
        INNER JOIN dbo.CustomerOrder c ON c.OrderId = ic.OrderId
        WHERE ic.DishId IS NOT NULL AND c.Status <> N'Cancelled'
        UNION ALL
        SELECT mp.DishId, ic.Quantity
        FROM dbo.OrderItem ic
        INNER JOIN dbo.CustomerOrder c ON c.OrderId = ic.OrderId
        INNER JOIN dbo.MenuDish mp ON mp.MenuId = ic.MenuId
        WHERE ic.MenuId IS NOT NULL AND c.Status <> N'Cancelled'
    ),
    Totals AS (
        SELECT DishId, SUM(PortionCount) AS TotalPortions
        FROM Portions
        GROUP BY DishId
    )
    SELECT TOP (@top) pd.*, t.TotalPortions
    FROM Totals t
    INNER JOIN dbo.DishDetails pd ON pd.DishId = t.DishId
    ORDER BY t.TotalPortions DESC, pd.Name;
END
GO

CREATE OR ALTER PROCEDURE dbo.CheckDishNameDuplicate
    @name  NVARCHAR(200),
    @excludeId INT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Dish WHERE Name = @name AND DishId <> @excludeId)
        SELECT 1 AS AlreadyExists;
    ELSE
        SELECT 0 AS AlreadyExists;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddDish
    @name        NVARCHAR(200),
    @price            DECIMAL(10,2),
    @portionSize DECIMAL(10,2),
    @stockQuantity DECIMAL(10,2),
    @description       NVARCHAR(MAX),
    @calories         INT,
    @fat         DECIMAL(5,2),
    @carbohydrates    DECIMAL(5,2),
    @protein        DECIMAL(5,2),
    @salt            DECIMAL(5,2),
    @categoryId     INT,
    @photoPath  NVARCHAR(500),
    @allergens        dbo.AllergenIdType READONLY,
    @dishId      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        INSERT INTO dbo.Dish (Name, Price, PortionSize, StockQuantity, Description,
                                  Calories, Fat, Carbohydrates, Protein, Salt, CategoryId)
        VALUES (@name, @price, @portionSize, @stockQuantity, @description,
                @calories, @fat, @carbohydrates, @protein, @salt, @categoryId);

        SET @dishId = SCOPE_IDENTITY();

        IF @photoPath IS NOT NULL AND LEN(@photoPath) > 0
            INSERT INTO dbo.Photo (DishId, FilePath) VALUES (@dishId, @photoPath);

        INSERT INTO dbo.DishAllergen (DishId, AllergenId)
        SELECT DISTINCT @dishId, AllergenId FROM @allergens;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- @photoAction: 'keep' | 'remove' | 'replace'
-- @stockQuantity is optional (NULL = the stock is not changed).
CREATE OR ALTER PROCEDURE dbo.UpdateDish
    @dishId      INT,
    @name        NVARCHAR(200),
    @price            DECIMAL(10,2),
    @portionSize DECIMAL(10,2),
    @description       NVARCHAR(MAX),
    @calories         INT,
    @fat         DECIMAL(5,2),
    @carbohydrates    DECIMAL(5,2),
    @protein        DECIMAL(5,2),
    @salt            DECIMAL(5,2),
    @categoryId     INT,
    @photoPath  NVARCHAR(500),
    @photoAction     NVARCHAR(20),
    @allergens        dbo.AllergenIdType READONLY,
    @stockQuantity DECIMAL(10,2) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Dish WHERE DishId = @dishId)
        THROW 52001, N'The dish does not exist.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.Dish
        SET Name        = @name,
            Price            = @price,
            PortionSize = @portionSize,
            StockQuantity = ISNULL(@stockQuantity, StockQuantity),
            Description       = @description,
            Calories         = @calories,
            Fat         = @fat,
            Carbohydrates    = @carbohydrates,
            Protein        = @protein,
            Salt            = @salt,
            CategoryId     = @categoryId
        WHERE DishId = @dishId;

        IF @photoAction IN (N'remove', N'replace')
            DELETE FROM dbo.Photo WHERE DishId = @dishId;

        IF @photoAction = N'replace' AND @photoPath IS NOT NULL AND LEN(@photoPath) > 0
            INSERT INTO dbo.Photo (DishId, FilePath) VALUES (@dishId, @photoPath);

        DELETE FROM dbo.DishAllergen WHERE DishId = @dishId;
        INSERT INTO dbo.DishAllergen (DishId, AllergenId)
        SELECT DISTINCT @dishId, AllergenId FROM @allergens;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.UpdateDishStock
    @dishId      INT,
    @stockQuantity DECIMAL(10,2)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Dish SET StockQuantity = @stockQuantity WHERE DishId = @dishId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetLowStockDishes
    @threshold INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.DishDetails
    WHERE StockQuantity <= @threshold
    ORDER BY StockQuantity;
END
GO

-- Returns the photo path through @deletedPhotoPathOutput, so the application
-- can delete the file from disk as well.
CREATE OR ALTER PROCEDURE dbo.DeleteDish
    @dishId            INT,
    @deletedPhotoPathOutput NVARCHAR(500) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Dish WHERE DishId = @dishId)
        THROW 52001, N'The dish does not exist.', 1;

    IF EXISTS (SELECT 1 FROM dbo.OrderItem WHERE DishId = @dishId)
        THROW 52002, N'The dish appears in existing orders and cannot be deleted.', 1;

    IF EXISTS (SELECT 1 FROM dbo.MenuDish WHERE DishId = @dishId)
        THROW 52003, N'The dish is part of a menu and cannot be deleted.', 1;

    SELECT TOP 1 @deletedPhotoPathOutput = FilePath
    FROM dbo.Photo
    WHERE DishId = @dishId
    ORDER BY PhotoId;

    -- Photo and DishAllergen rows are deleted automatically (ON DELETE CASCADE).
    DELETE FROM dbo.Dish WHERE DishId = @dishId;
END
GO

-- =====================================================================
-- DELIVERY ADDRESSES
-- The optional @userId parameter checks the owner of the address
-- (used by the API so a customer cannot change somebody else's addresses).
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAddressesByUser
    @userId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT AddressId, UserId, Address, IsDefault
    FROM dbo.DeliveryAddress
    WHERE UserId = @userId
    ORDER BY IsDefault DESC, AddressId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetDefaultAddress
    @userId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 1 AddressId, UserId, Address, IsDefault
    FROM dbo.DeliveryAddress
    WHERE UserId = @userId
    ORDER BY IsDefault DESC, AddressId;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddAddress
    @userId  INT,
    @address        NVARCHAR(500),
    @isDefault BIT,
    @addressId      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    -- A user's first address automatically becomes the default one.
    IF NOT EXISTS (SELECT 1 FROM dbo.DeliveryAddress WHERE UserId = @userId)
        SET @isDefault = 1;

    IF @isDefault = 1
        UPDATE dbo.DeliveryAddress SET IsDefault = 0
        WHERE UserId = @userId AND IsDefault = 1;

    INSERT INTO dbo.DeliveryAddress (UserId, Address, IsDefault)
    VALUES (@userId, @address, @isDefault);

    SET @addressId = SCOPE_IDENTITY();

    COMMIT TRANSACTION;
END
GO

CREATE OR ALTER PROCEDURE dbo.ModifyAddress
    @addressId     INT,
    @address       NVARCHAR(500),
    @userId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.DeliveryAddress
                   WHERE AddressId = @addressId
                     AND (@userId IS NULL OR UserId = @userId))
        THROW 51004, N'The address does not exist.', 1;

    UPDATE dbo.DeliveryAddress SET Address = @address WHERE AddressId = @addressId;
END
GO

CREATE OR ALTER PROCEDURE dbo.SetDefaultAddress
    @addressId     INT,
    @userId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @ownerId INT;
    SELECT @ownerId = UserId FROM dbo.DeliveryAddress WHERE AddressId = @addressId;

    IF @ownerId IS NULL OR (@userId IS NOT NULL AND @ownerId <> @userId)
        THROW 51004, N'The address does not exist.', 1;

    BEGIN TRANSACTION;
    UPDATE dbo.DeliveryAddress SET IsDefault = 0
    WHERE UserId = @ownerId AND IsDefault = 1;

    UPDATE dbo.DeliveryAddress SET IsDefault = 1 WHERE AddressId = @addressId;
    COMMIT TRANSACTION;
END
GO

CREATE OR ALTER PROCEDURE dbo.DeleteAddress
    @addressId     INT,
    @userId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @ownerId INT, @wasDefault BIT;
    SELECT @ownerId = UserId, @wasDefault = IsDefault
    FROM dbo.DeliveryAddress WHERE AddressId = @addressId;

    IF @ownerId IS NULL OR (@userId IS NOT NULL AND @ownerId <> @userId)
        THROW 51004, N'The address does not exist.', 1;

    BEGIN TRANSACTION;

    -- Old orders keep their history (DeliveryAddressId becomes NULL - ON DELETE SET NULL).
    DELETE FROM dbo.DeliveryAddress WHERE AddressId = @addressId;

    -- If the default address was deleted, the next address becomes the default one.
    IF @wasDefault = 1
        UPDATE TOP (1) dbo.DeliveryAddress SET IsDefault = 1
        WHERE UserId = @ownerId;

    COMMIT TRANSACTION;
END
GO

-- =====================================================================
-- MENUS (combos)
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetMenusByCategory
    @categoryId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT m.MenuId, m.Name, m.CategoryId
    FROM dbo.Menu m
    WHERE m.CategoryId = @categoryId
    ORDER BY m.Name;

    SELECT mp.MenuId, mp.DishId, mp.PortionSize,
           p.Name, p.Price, p.PortionSize AS DishPortionSize, p.StockQuantity
    FROM dbo.MenuDish mp
    INNER JOIN dbo.Menu m ON m.MenuId = mp.MenuId
    INNER JOIN dbo.Dish p ON p.DishId = mp.DishId
    WHERE m.CategoryId = @categoryId;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddMenu
    @name    NVARCHAR(200),
    @categoryId INT,
    @components  dbo.MenuDishType READONLY,
    @menuId     INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    INSERT INTO dbo.Menu (Name, CategoryId) VALUES (@name, @categoryId);
    SET @menuId = SCOPE_IDENTITY();

    INSERT INTO dbo.MenuDish (MenuId, DishId, PortionSize)
    SELECT @menuId, DishId, PortionSize FROM @components;

    COMMIT TRANSACTION;
END
GO

-- =====================================================================
-- ORDERS
-- The procedures that return orders have two result sets:
--   1) the order headers   2) the order rows (items)
-- =====================================================================

-- ============================================================================
-- STOCK AND ORDERS
-- Rule (invariant): every order that is NOT cancelled has its stock reserved.
--   * placing                      -> the stock is decreased (reservation);
--   * cancelling                   -> the stock is added back;
--   * reactivating a cancelled order -> it is reserved again;
--   * delivery / other changes     -> the stock no longer changes.
-- Why not "decrease on delivery", as before: the check when placing compared
-- the request with the current stock but ignored orders not confirmed yet. Two orders
-- of 10 portions each could both pass when the stock was enough for 10.
-- Also, Delivered -> Registered -> Delivered decreased the stock twice.
-- StockQuantity now means "stock available for new orders".
-- ============================================================================
CREATE OR ALTER PROCEDURE dbo.AdjustOrderStock
    @orderId INT,
    @direction  INT   -- -1 = reserve (decrease the stock), +1 = release (add it back)
AS
BEGIN
    SET NOCOUNT ON;

    IF @@TRANCOUNT = 0
        THROW 51020, N'AdjustOrderStock must be called inside a transaction.', 1;
    IF @direction NOT IN (-1, 1)
        THROW 51021, N'The direction must be -1 or 1.', 1;

    -- Total requirement per dish: ordered directly + contained in menus.
    -- Aggregated before the UPDATE: an UPDATE with a JOIN that finds several rows
    -- for the same dish applies only one of them.
    DECLARE @required TABLE (DishId INT PRIMARY KEY, Grams DECIMAL(12,2) NOT NULL);
    INSERT INTO @required (DishId, Grams)
    SELECT DishId, SUM(Grams)
    FROM (
        SELECT pr.DishId, pr.PortionSize * ic.Quantity AS Grams
        FROM dbo.OrderItem ic
        INNER JOIN dbo.Dish pr ON pr.DishId = ic.DishId
        WHERE ic.OrderId = @orderId AND ic.DishId IS NOT NULL
        UNION ALL
        SELECT mp.DishId, mp.PortionSize * ic.Quantity
        FROM dbo.OrderItem ic
        INNER JOIN dbo.MenuDish mp ON mp.MenuId = ic.MenuId
        WHERE ic.OrderId = @orderId AND ic.MenuId IS NOT NULL
    ) AS x
    GROUP BY DishId;

    -- UPDLOCK keeps the rows read locked until the end of the transaction.
    -- A second simultaneous order for the same dishes waits here until
    -- the first one finishes, then reads the already decreased stock. Without the lock,
    -- both would read the same stock and both would pass the check.
    DECLARE @stock TABLE (DishId INT PRIMARY KEY, Name NVARCHAR(200), Available DECIMAL(12,2), Required DECIMAL(12,2));
    INSERT INTO @stock (DishId, Name, Available, Required)
    SELECT p.DishId, p.Name, p.StockQuantity, n.Grams
    FROM dbo.Dish p WITH (UPDLOCK, ROWLOCK)
    INNER JOIN @required n ON n.DishId = p.DishId;

    IF @direction = -1
    BEGIN
        DECLARE @name NVARCHAR(200), @msg NVARCHAR(500);
        SELECT TOP 1 @name = Name FROM @stock WHERE Available < Required ORDER BY Name;
        IF @name IS NOT NULL
        BEGIN
            SET @msg = N'Insufficient stock for the dish: ' + @name;
            THROW 51000, @msg, 1;
        END
    END

    UPDATE p
    SET p.StockQuantity = p.StockQuantity + @direction * n.Grams
    FROM dbo.Dish p
    INNER JOIN @required n ON n.DishId = p.DishId;
END
GO

CREATE OR ALTER PROCEDURE dbo.PlaceOrder
    @userId       INT,
    @deliveryAddressId    INT,
    @orderCode         NVARCHAR(20),
    @estimatedDelivery DATETIME,
    @foodCost        DECIMAL(10,2),
    @deliveryCost      DECIMAL(10,2),
    @discount           DECIMAL(10,2),
    @orderItems       dbo.OrderItemType READONLY,
    @orderId          INT OUTPUT,
    @stripePaymentId      NVARCHAR(255) = NULL   -- NULL = cash on delivery
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM @orderItems)
            THROW 51001, N'The order contains no items.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.DeliveryAddress
                       WHERE AddressId = @deliveryAddressId AND UserId = @userId)
            THROW 51003, N'The delivery address does not belong to the user.', 1;

        INSERT INTO dbo.CustomerOrder (OrderCode, UserId, DeliveryAddressId, OrderDate,
                                 EstimatedDelivery, Status, FoodCost, DeliveryCost, Discount, StripePaymentId)
        VALUES (@orderCode, @userId, @deliveryAddressId, GETDATE(),
                @estimatedDelivery, N'Registered', @foodCost, @deliveryCost, @discount, @stripePaymentId);

        SET @orderId = SCOPE_IDENTITY();

        INSERT INTO dbo.OrderItem (OrderId, DishId, MenuId, Quantity)
        SELECT @orderId, DishId, MenuId, Quantity FROM @orderItems;

        -- Reserve the stock. If it is not enough, THROW 51000 rolls back the whole transaction,
        -- so the CustomerOrder / OrderItem rows inserted above disappear too.
        EXEC dbo.AdjustOrderStock @orderId = @orderId, @direction = -1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- The order created for an online payment (or nothing if the payment has not become an order yet).
CREATE OR ALTER PROCEDURE dbo.GetOrderIdByPayment
    @stripePaymentId NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT OrderId FROM dbo.CustomerOrder WHERE StripePaymentId = @stripePaymentId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetOrderById
    @orderId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.OrderDetails WHERE OrderId = @orderId;
    SELECT * FROM dbo.OrderItemDetails WHERE OrderId = @orderId;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetManagerOrders
    @activeOnly BIT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT * FROM dbo.OrderDetails
    WHERE @activeOnly = 0 OR Status NOT IN (N'Delivered', N'Cancelled')
    ORDER BY OrderDate DESC;

    SELECT icd.*
    FROM dbo.OrderItemDetails icd
    INNER JOIN dbo.CustomerOrder c ON c.OrderId = icd.OrderId
    WHERE @activeOnly = 0 OR c.Status NOT IN (N'Delivered', N'Cancelled');
END
GO

CREATE OR ALTER PROCEDURE dbo.GetCustomerOrders
    @userId INT,
    @activeOnly   BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT * FROM dbo.OrderDetails
    WHERE UserId = @userId
      AND (@activeOnly = 0 OR Status NOT IN (N'Delivered', N'Cancelled'))
    ORDER BY OrderDate DESC;

    SELECT icd.*
    FROM dbo.OrderItemDetails icd
    INNER JOIN dbo.CustomerOrder c ON c.OrderId = icd.OrderId
    WHERE c.UserId = @userId
      AND (@activeOnly = 0 OR c.Status NOT IN (N'Delivered', N'Cancelled'));
END
GO

CREATE OR ALTER PROCEDURE dbo.GetDeliveryOrders
AS
BEGIN
    SET NOCOUNT ON;

    SELECT * FROM dbo.OrderDetails
    WHERE Status = N'OutForDelivery'
    ORDER BY OrderDate DESC;

    SELECT icd.*
    FROM dbo.OrderItemDetails icd
    INNER JOIN dbo.CustomerOrder c ON c.OrderId = icd.OrderId
    WHERE c.Status = N'OutForDelivery';
END
GO

-- Changes the status; on cancellation it releases the reserved stock (see AdjustOrderStock).
CREATE OR ALTER PROCEDURE dbo.UpdateOrderStatus
    @orderId INT,
    @newStatus NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @oldStatus NVARCHAR(30);

    BEGIN TRY
        BEGIN TRANSACTION;

        -- UPDLOCK: two simultaneous requests for the same order run one after the other,
        -- so the stock cannot be released twice.
        SELECT @oldStatus = Status
        FROM dbo.CustomerOrder WITH (UPDLOCK, ROWLOCK)
        WHERE OrderId = @orderId;

        IF @oldStatus IS NULL
            THROW 51010, N'The order does not exist.', 1;

        IF @oldStatus <> @newStatus
        BEGIN
            UPDATE dbo.CustomerOrder SET Status = @newStatus WHERE OrderId = @orderId;

            IF @oldStatus <> N'Cancelled' AND @newStatus = N'Cancelled'
                EXEC dbo.AdjustOrderStock @orderId = @orderId, @direction = 1;   -- the portions return to the menu
            ELSE IF @oldStatus = N'Cancelled' AND @newStatus <> N'Cancelled'
                EXEC dbo.AdjustOrderStock @orderId = @orderId, @direction = -1;  -- reactivated order
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.GetCustomerOrderCountInInterval
    @userId INT,
    @days         INT
AS
BEGIN
    SET NOCOUNT ON;
    -- Only DELIVERED orders are counted. If unconfirmed orders were counted too,
    -- someone could place 3 orders, get the discount on the 4th, then cancel the first 3.
    SELECT COUNT(*) AS OrderCount
    FROM dbo.CustomerOrder
    WHERE UserId = @userId
      AND Status = N'Delivered'
      AND OrderDate >= DATEADD(DAY, -@days, GETDATE());
END
GO
