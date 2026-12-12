-- =====================================================================
-- Script 04: Test data
-- Run on a NEW database, after scripts 01, 02 and 03.
--
-- Test accounts (passwords are stored only as BCrypt hashes):
--   Customer        : customer@carol.ro / Customer123!
--   Chef            : chef@carol.ro     / Chef123!
--   Manager         : manager@carol.ro  / Manager123!
--   Delivery driver : driver1@carol.ro  / Driver123!
--   Delivery driver : driver2@carol.ro  / Driver123!
-- =====================================================================

USE RestaurantCarol;
GO

-- The filtered index UX_DeliveryAddress_Default requires QUOTED_IDENTIFIER and ANSI_NULLS = ON
-- (sqlcmd starts with QUOTED_IDENTIFIER OFF, so they are set explicitly).
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

SET NOCOUNT ON;
GO

-- ===== CATEGORIES =====
INSERT INTO Category (Name, Type) VALUES
    (N'Breakfast', N'Food'),
    (N'Starters', N'Food'),
    (N'Salads', N'Food'),
    (N'Soups', N'Food'),
    (N'Finger Food', N'Food'),
    (N'Poultry Dishes', N'Food'),
    (N'Pork Dishes', N'Food'),
    (N'Turkish Menu', N'Food'),
    (N'Traditional Dishes', N'Food'),
    (N'Fish & Seafood', N'Food'),
    (N'Pasta & More', N'Food'),
    (N'Side Dishes', N'Food'),
    (N'Side Salads', N'Food'),
    (N'Desserts', N'Food'),
    (N'Pizza', N'Food'),
    (N'Extras', N'Food'),
    (N'Drinks', N'Drinks');
GO

-- ===== ALLERGENS =====
INSERT INTO Allergen (Name) VALUES
    (N'Gluten'), (N'Eggs'), (N'Milk'), (N'Celery'), (N'Mustard'), (N'Sesame'), (N'Soy'),
    (N'Fish'), (N'Crustaceans'), (N'Molluscs'), (N'Peanuts'),
    (N'Tree Nuts'), (N'Sulphites'), (N'Lupin');
GO

-- ===== DISHES (with allergens and photos, added through the AddDish procedure) =====
DECLARE @id INT;
DECLARE @allergens dbo.AllergenIdType;

DELETE FROM @allergens;
INSERT INTO @allergens SELECT AllergenId FROM Allergen WHERE Name IN (N'Eggs', N'Milk', N'Celery');
EXEC AddDish @name = N'Greek-Style Chicken Soup', @price = 28.50, @portionSize = 380, @stockQuantity = 5000,
    @description = N'Chicken soup with sour cream, egg, vegetables, jasmine rice and lemon',
    @calories = 300, @fat = 18.0, @carbohydrates = 15.0, @protein = 20.0, @salt = 2.1,
    @categoryId = 4, @photoPath = N'/Images/chicken-soup.png', @allergens = @allergens, @dishId = @id OUTPUT;

DELETE FROM @allergens;
INSERT INTO @allergens SELECT AllergenId FROM Allergen WHERE Name IN (N'Milk');
EXEC AddDish @name = N'Greek Salad', @price = 24.00, @portionSize = 350, @stockQuantity = 3000,
    @description = N'Tomatoes, cucumbers, bell pepper, red onion, olives, feta cheese, olive oil',
    @calories = 280, @fat = 22.0, @carbohydrates = 12.0, @protein = 8.0, @salt = 1.8,
    @categoryId = 3, @photoPath = N'/Images/greek-salad.png', @allergens = @allergens, @dishId = @id OUTPUT;

DELETE FROM @allergens;
EXEC AddDish @name = N'Grilled Chicken Breast', @price = 32.00, @portionSize = 250, @stockQuantity = 4000,
    @description = N'Marinated chicken breast with spices, served with a side dish of your choice',
    @calories = 320, @fat = 8.0, @carbohydrates = 2.0, @protein = 45.0, @salt = 1.5,
    @categoryId = 6, @photoPath = N'/Images/chicken-breast.png', @allergens = @allergens, @dishId = @id OUTPUT;

DELETE FROM @allergens;
EXEC AddDish @name = N'French Fries', @price = 12.00, @portionSize = 200, @stockQuantity = 8000,
    @description = N'Crispy french fries, sea salt',
    @calories = 350, @fat = 15.0, @carbohydrates = 48.0, @protein = 5.0, @salt = 1.2,
    @categoryId = 12, @photoPath = NULL, @allergens = @allergens, @dishId = @id OUTPUT;

DELETE FROM @allergens;
INSERT INTO @allergens SELECT AllergenId FROM Allergen WHERE Name IN (N'Fish');
EXEC AddDish @name = N'Grilled Trout', @price = 45.00, @portionSize = 300, @stockQuantity = 2000,
    @description = N'Fresh grilled trout, lemon, aromatic herbs',
    @calories = 420, @fat = 22.0, @carbohydrates = 0.0, @protein = 38.0, @salt = 1.6,
    @categoryId = 10, @photoPath = NULL, @allergens = @allergens, @dishId = @id OUTPUT;

DELETE FROM @allergens;
EXEC AddDish @name = N'Coca-Cola', @price = 8.00, @portionSize = 330, @stockQuantity = 10000,
    @description = NULL, @calories = NULL, @fat = NULL, @carbohydrates = NULL, @protein = NULL, @salt = NULL,
    @categoryId = 17, @photoPath = NULL, @allergens = @allergens, @dishId = @id OUTPUT;

DELETE FROM @allergens;
INSERT INTO @allergens SELECT AllergenId FROM Allergen WHERE Name IN (N'Gluten', N'Eggs', N'Milk', N'Mustard', N'Fish');
EXEC AddDish @name = N'Hummus with Beef Strips', @price = 56.50, @portionSize = 420, @stockQuantity = 4200,
    @description = N'Chickpea and tahini hummus with olive oil, lemon juice and garlic, topped with tender beef strips, pomegranate, sumac and sesame, served with flatbread.',
    @calories = 720, @fat = 42, @carbohydrates = NULL, @protein = NULL, @salt = NULL,
    @categoryId = 2, @photoPath = N'/Images/hummus.png', @allergens = @allergens, @dishId = @id OUTPUT;
GO

-- ===== A SAMPLE MENU: "Trout Menu" (trout 300 g + fries 200 g) =====
DECLARE @menuId INT;
DECLARE @components dbo.MenuDishType;
INSERT INTO @components (DishId, PortionSize)
SELECT DishId, 300 FROM Dish WHERE Name = N'Grilled Trout'
UNION ALL
SELECT DishId, 200 FROM Dish WHERE Name = N'French Fries';

EXEC AddMenu @name = N'Trout Menu', @categoryId = 10, @components = @components, @menuId = @menuId OUTPUT;
GO

-- ===== USERS =====
INSERT INTO AppUser (LastName, FirstName, Email, Phone, PasswordHash, Role) VALUES
    (N'Popescu',    N'Ion',    N'customer@carol.ro', N'0721234567',
     N'$2a$11$sn.ECS1EQ3WN6yO33.iLm.m2.8RjOW7WH569/kKd0/PAYADyBlEvW', N'Customer'),
    (N'Ionescu',    N'Maria',  N'chef@carol.ro',     N'0731234567',
     N'$2a$11$Fjiy49cGCnqcT4doXK2NeeDhXFmXsppMf4oIGQsyRwKOK7e5nuqgm', N'Chef'),
    (N'Marinescu',  N'Andrei', N'manager@carol.ro',  N'0741234567',
     N'$2a$11$nRvVEsv5nR1T0FUmi7TqruJv/rmnIf/PKANSCHbn8ANWeOk0wW6Hi', N'Manager'),
    (N'Vasilescu',  N'George', N'driver1@carol.ro',  N'0740111111',
     N'$2a$11$oUoUnCIvcsbJRg6932VeIuGomIN.vOqqa.v82ece4EXGEHEZdraQm', N'DeliveryDriver'),
    (N'Popa',       N'Dan',    N'driver2@carol.ro',  N'0740222222',
     N'$2a$11$oUoUnCIvcsbJRg6932VeIuGomIN.vOqqa.v82ece4EXGEHEZdraQm', N'DeliveryDriver');
GO

-- ===== AN ADDRESS + A DELIVERED ORDER FOR THE TEST CUSTOMER =====
DECLARE @customerId INT = (SELECT UserId FROM AppUser WHERE Email = N'customer@carol.ro');
DECLARE @addressId INT, @orderId INT;

EXEC AddAddress @userId = @customerId, @address = N'10 Mihai Eminescu Street, Braila',
    @isDefault = 1, @addressId = @addressId OUTPUT;

DECLARE @items dbo.OrderItemType;
INSERT INTO @items (DishId, MenuId, Quantity)
SELECT DishId, NULL, 2 FROM Dish WHERE Name = N'Greek-Style Chicken Soup'
UNION ALL
SELECT DishId, NULL, 1 FROM Dish WHERE Name = N'French Fries';

-- 2 x 28.50 + 1 x 12.00 = 69.00 RON; under 100 RON => 15 RON delivery.
DECLARE @deliveryTime DATETIME = DATEADD(MINUTE, 60, GETDATE());
EXEC PlaceOrder @userId = @customerId, @deliveryAddressId = @addressId, @orderCode = N'RC-TEST-0001',
    @estimatedDelivery = @deliveryTime, @foodCost = 69.00, @deliveryCost = 15.00, @discount = 0,
    @orderItems = @items, @orderId = @orderId OUTPUT;

EXEC UpdateOrderStatus @orderId = @orderId, @newStatus = N'Delivered';
GO

-- ===== CHECK =====
SELECT 'Categories' AS TableName, COUNT(*) AS RowsCount FROM Category
UNION ALL SELECT 'Allergens', COUNT(*) FROM Allergen
UNION ALL SELECT 'Dishes', COUNT(*) FROM Dish
UNION ALL SELECT 'DishAllergens', COUNT(*) FROM DishAllergen
UNION ALL SELECT 'Photos', COUNT(*) FROM Photo
UNION ALL SELECT 'Menus', COUNT(*) FROM Menu
UNION ALL SELECT 'Users', COUNT(*) FROM AppUser
UNION ALL SELECT 'Addresses', COUNT(*) FROM DeliveryAddress
UNION ALL SELECT 'Orders', COUNT(*) FROM CustomerOrder;
GO
