-- =====================================================================
-- Script 07: Removing the combo menus (a package of several dishes)
--
-- For a database created BEFORE the combo menus were removed. It:
--   1. deletes the orders that contain a combo menu (with their rows);
--   2. drops the procedures and the table types that use the menus;
--   3. drops the OrderItem.MenuId column (every order row is now a dish)
--      and the Menu / MenuDish tables.
-- Run order: this script -> 03_StoredProcedures.sql (recreates PlaceOrder, the
-- OrderItemDetails view, GetTopPopularDishes, AdjustOrderStock and DeleteDish without the menus).
-- A new database is created without the menus by 01 and 02.
-- The "Turkish Menu" CATEGORY is a normal category of dishes and stays.
-- Make a backup before running it: the deleted orders cannot be brought back.
-- =====================================================================

USE RestaurantCarol;
GO

-- The filtered index on DeliveryAddress requires these settings for any ALTER TABLE on the database's tables
-- (sqlcmd starts with QUOTED_IDENTIFIER OFF; SSMS has both ON).
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.OrderItem', N'MenuId') IS NOT NULL
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    -- 1. The orders with a combo menu. Their stock is not given back: the orders that are not
    --    cancelled were delivered (the food was used); OrderItem rows go with ON DELETE CASCADE.
    EXEC(N'
    DELETE FROM dbo.CustomerOrder
    WHERE OrderId IN (SELECT OrderId FROM dbo.OrderItem WHERE MenuId IS NOT NULL);');

    -- 2. Objects that use the menus or the old dbo.OrderItemType (with MenuId).
    DROP PROCEDURE IF EXISTS dbo.GetMenusByCategory;
    DROP PROCEDURE IF EXISTS dbo.AddMenu;
    DROP PROCEDURE IF EXISTS dbo.PlaceOrder;   -- recreated by script 03 with the new type

    IF TYPE_ID(N'dbo.MenuDishType') IS NOT NULL DROP TYPE dbo.MenuDishType;
    IF TYPE_ID(N'dbo.OrderItemType') IS NOT NULL DROP TYPE dbo.OrderItemType;
    EXEC(N'CREATE TYPE dbo.OrderItemType AS TABLE (DishId INT NOT NULL, Quantity INT NOT NULL);');

    -- 3. OrderItem keeps only dishes.
    ALTER TABLE dbo.OrderItem DROP CONSTRAINT CK_OrderItem_DishOrMenu;
    ALTER TABLE dbo.OrderItem DROP CONSTRAINT FK_OrderItem_Menu;
    ALTER TABLE dbo.OrderItem DROP COLUMN MenuId;
    ALTER TABLE dbo.OrderItem ALTER COLUMN DishId INT NOT NULL;

    DROP TABLE IF EXISTS dbo.MenuDish;
    DROP TABLE IF EXISTS dbo.Menu;

    COMMIT TRANSACTION;
END
GO

-- Check: both lines must show 0.
SELECT N'Menu tables left' AS [Check], COUNT(*) AS Value
FROM sys.tables WHERE name IN (N'Menu', N'MenuDish')
UNION ALL
SELECT N'OrderItem.MenuId column', CASE WHEN COL_LENGTH(N'dbo.OrderItem', N'MenuId') IS NULL THEN 0 ELSE 1 END;
GO
