-- =====================================================================
-- Script 01: Creating the database and its tables (3NF)
-- Run order for a NEW database: 01 -> 02 -> 03 -> 04
-- For a database created before the "Redeem points" feature: 06, then 03.
-- For a database that still has the combo menus (tables Menu / MenuDish): 07, then 03.
-- For an EXISTING database created with the old Romanian-named scripts, run
-- 01, then 05_MigrateFromRomanianSchema.sql, then 02 and 03.
--
-- Normalization notes (3NF):
--  * CustomerOrder has NO TotalCost column: it would be computed from
--    FoodCost + DeliveryCost - Discount (other non-key columns of the
--    same row) => transitive dependency => breaks 3NF.
--    The total is computed when reading.
--  * AppUser has NO Points column: points are derived from orders
--    (see the LoyaltyPoints view in script 03).
--  * AppUser has NO address column: a user can have several
--    addresses => separate DeliveryAddress table (1:N relationship).
--  * FoodCost / DeliveryCost / Discount are stored: they are the values
--    "frozen" at the time of the order. A dish price can change later,
--    so they do NOT functionally depend on Dish.Price.
--  * PointsRedeemed = the loyalty points used on the order. Their value in RON is
--    part of Discount, frozen at the time of the order: the value of a point is a
--    setting (appsettings.json) that can change later, so Discount does NOT
--    functionally depend on PointsRedeemed.
-- =====================================================================

IF DB_ID(N'RestaurantCarol') IS NULL
    CREATE DATABASE RestaurantCarol;
GO

USE RestaurantCarol;
GO

-- The filtered index UX_DeliveryAddress_Default requires QUOTED_IDENTIFIER and ANSI_NULLS = ON,
-- both when it is created and in the procedures that write to DeliveryAddress (the setting is stored
-- when a procedure is created). SSMS has them ON by default, but sqlcmd starts with
-- QUOTED_IDENTIFIER OFF, so they are set explicitly for the script to work everywhere.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

CREATE TABLE Category (
    CategoryId INT IDENTITY(1,1) CONSTRAINT PK_Category PRIMARY KEY,
    Name    NVARCHAR(100) NOT NULL CONSTRAINT UQ_Category_Name UNIQUE,
    Type         NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Category_Type CHECK (Type IN (N'Food', N'Drinks'))
);
GO

CREATE TABLE Allergen (
    AllergenId INT IDENTITY(1,1) CONSTRAINT PK_Allergen PRIMARY KEY,
    Name  NVARCHAR(100) NOT NULL CONSTRAINT UQ_Allergen_Name UNIQUE
);
GO

CREATE TABLE AppUser (
    UserId INT IDENTITY(1,1) CONSTRAINT PK_AppUser PRIMARY KEY,
    LastName         NVARCHAR(100) NOT NULL,
    FirstName      NVARCHAR(100) NOT NULL,
    Email        NVARCHAR(200) NOT NULL CONSTRAINT UQ_AppUser_Email UNIQUE,
    Phone      NVARCHAR(20)  NULL,
    PasswordHash   NVARCHAR(500) NOT NULL,
    Role          NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_AppUser_Role CHECK (Role IN (N'Customer', N'Chef', N'DeliveryDriver', N'Manager'))
);
GO

CREATE TABLE DeliveryAddress (
    AddressId      INT IDENTITY(1,1) CONSTRAINT PK_DeliveryAddress PRIMARY KEY,
    UserId  INT NOT NULL,
    Address        NVARCHAR(500) NOT NULL,
    IsDefault BIT NOT NULL CONSTRAINT DF_DeliveryAddress_IsDefault DEFAULT 0,
    CONSTRAINT FK_DeliveryAddress_AppUser
        FOREIGN KEY (UserId) REFERENCES AppUser(UserId) ON DELETE CASCADE
);
GO

-- A user can have at most one default address (filtered unique index).
CREATE UNIQUE INDEX UX_DeliveryAddress_Default
    ON DeliveryAddress(UserId) WHERE IsDefault = 1;
GO

CREATE TABLE Dish (
    DishId      INT IDENTITY(1,1) CONSTRAINT PK_Dish PRIMARY KEY,
    Name        NVARCHAR(200) NOT NULL CONSTRAINT UQ_Dish_Name UNIQUE,
    Price            DECIMAL(10,2) NOT NULL CONSTRAINT CK_Dish_Price CHECK (Price > 0),
    PortionSize DECIMAL(10,2) NOT NULL CONSTRAINT CK_Dish_PortionSize CHECK (PortionSize > 0),
    StockQuantity DECIMAL(10,2) NOT NULL
        CONSTRAINT DF_Dish_StockQuantity DEFAULT 0
        CONSTRAINT CK_Dish_StockQuantity CHECK (StockQuantity >= 0),
    Description       NVARCHAR(MAX) NULL,
    Calories         INT NULL,
    Fat         DECIMAL(5,2) NULL,
    Carbohydrates    DECIMAL(5,2) NULL,
    Protein        DECIMAL(5,2) NULL,
    Salt            DECIMAL(5,2) NULL,
    CategoryId     INT NOT NULL,
    CONSTRAINT FK_Dish_Category
        FOREIGN KEY (CategoryId) REFERENCES Category(CategoryId)
);
GO

CREATE TABLE Photo (
    PhotoId INT IDENTITY(1,1) CONSTRAINT PK_Photo PRIMARY KEY,
    DishId   INT NOT NULL,
    FilePath   NVARCHAR(500) NOT NULL,
    CONSTRAINT FK_Photo_Dish
        FOREIGN KEY (DishId) REFERENCES Dish(DishId) ON DELETE CASCADE
);
GO

CREATE TABLE DishAllergen (
    DishId INT NOT NULL,
    AllergenId  INT NOT NULL,
    CONSTRAINT PK_DishAllergen PRIMARY KEY (DishId, AllergenId),
    CONSTRAINT FK_DishAllergen_Dish
        FOREIGN KEY (DishId) REFERENCES Dish(DishId) ON DELETE CASCADE,
    CONSTRAINT FK_DishAllergen_Allergen
        FOREIGN KEY (AllergenId) REFERENCES Allergen(AllergenId) ON DELETE CASCADE
);
GO

CREATE TABLE CustomerOrder (
    OrderId          INT IDENTITY(1,1) CONSTRAINT PK_CustomerOrder PRIMARY KEY,
    OrderCode         NVARCHAR(20) NOT NULL CONSTRAINT UQ_CustomerOrder_OrderCode UNIQUE,
    UserId       INT NOT NULL,
    -- NULL if the customer deleted the address later (the order history is kept).
    DeliveryAddressId    INT NULL,
    OrderDate        DATETIME NOT NULL CONSTRAINT DF_CustomerOrder_OrderDate DEFAULT GETDATE(),
    EstimatedDelivery DATETIME NULL,
    Status              NVARCHAR(30) NOT NULL
        CONSTRAINT DF_CustomerOrder_Status DEFAULT N'Registered'
        CONSTRAINT CK_CustomerOrder_Status CHECK (Status IN (N'Registered', N'Preparing', N'OutForDelivery', N'Delivered', N'Cancelled')),
    FoodCost        DECIMAL(10,2) NOT NULL CONSTRAINT CK_CustomerOrder_FoodCost CHECK (FoodCost >= 0),
    DeliveryCost      DECIMAL(10,2) NOT NULL CONSTRAINT CK_CustomerOrder_DeliveryCost CHECK (DeliveryCost >= 0),
    Discount           DECIMAL(10,2) NOT NULL CONSTRAINT CK_CustomerOrder_Discount CHECK (Discount >= 0),
    -- Loyalty points used on this order (their value is included in Discount).
    PointsRedeemed     INT NOT NULL CONSTRAINT DF_CustomerOrder_PointsRedeemed DEFAULT 0
        CONSTRAINT CK_CustomerOrder_PointsRedeemed CHECK (PointsRedeemed >= 0),
    -- Stripe payment session id; NULL = cash on delivery.
    StripePaymentId      NVARCHAR(255) NULL,
    CONSTRAINT FK_CustomerOrder_AppUser
        FOREIGN KEY (UserId) REFERENCES AppUser(UserId),
    CONSTRAINT FK_CustomerOrder_DeliveryAddress
        FOREIGN KEY (DeliveryAddressId) REFERENCES DeliveryAddress(AddressId) ON DELETE SET NULL
);
GO

-- An online payment can belong to a single order (protection against double confirmation).
CREATE UNIQUE INDEX UX_CustomerOrder_StripePaymentId ON CustomerOrder(StripePaymentId) WHERE StripePaymentId IS NOT NULL;
GO

CREATE TABLE OrderItem (
    OrderItemId INT IDENTITY(1,1) CONSTRAINT PK_OrderItem PRIMARY KEY,
    OrderId     INT NOT NULL,
    DishId    INT NOT NULL,
    Quantity     INT NOT NULL CONSTRAINT CK_OrderItem_Quantity CHECK (Quantity > 0),
    CONSTRAINT FK_OrderItem_CustomerOrder
        FOREIGN KEY (OrderId) REFERENCES CustomerOrder(OrderId) ON DELETE CASCADE,
    CONSTRAINT FK_OrderItem_Dish
        FOREIGN KEY (DishId) REFERENCES Dish(DishId)
);
GO
