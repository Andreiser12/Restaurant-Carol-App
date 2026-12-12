-- =====================================================================
-- Script 02: Table types (Table-Valued Parameters)
-- They allow sending a whole list (e.g. the allergens of a dish,
-- the items of an order) in a single stored procedure call.
-- Created only if they do not exist yet (the script can be run several times).
-- =====================================================================

USE RestaurantCarol;
GO

IF TYPE_ID(N'dbo.AllergenIdType') IS NULL
    CREATE TYPE dbo.AllergenIdType AS TABLE
    (
        AllergenId INT NOT NULL
    );
GO

IF TYPE_ID(N'dbo.OrderItemType') IS NULL
    CREATE TYPE dbo.OrderItemType AS TABLE
    (
        DishId INT NULL,
        MenuId    INT NULL,
        Quantity  INT NOT NULL
    );
GO

IF TYPE_ID(N'dbo.MenuDishType') IS NULL
    CREATE TYPE dbo.MenuDishType AS TABLE
    (
        DishId      INT NOT NULL,
        PortionSize DECIMAL(10,2) NOT NULL
    );
GO
