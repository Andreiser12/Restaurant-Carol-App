-- =====================================================================
-- Script 06: Using loyalty points at checkout ("Redeem")
--
-- For a database created BEFORE this feature. Adds the PointsRedeemed column
-- to CustomerOrder (0 for all the existing orders).
-- Run order: this script -> 03_StoredProcedures.sql (the LoyaltyPoints and OrderDetails
-- views and the PlaceOrder procedure use the new column).
-- A new database already gets the column from 01_CreateTables.sql.
-- =====================================================================

USE RestaurantCarol;
GO

-- The filtered index on DeliveryAddress requires these settings for any ALTER TABLE on the database's tables
-- (sqlcmd starts with QUOTED_IDENTIFIER OFF; SSMS has both ON).
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.CustomerOrder', N'PointsRedeemed') IS NULL
BEGIN
    ALTER TABLE dbo.CustomerOrder ADD
        PointsRedeemed INT NOT NULL
            CONSTRAINT DF_CustomerOrder_PointsRedeemed DEFAULT 0
            CONSTRAINT CK_CustomerOrder_PointsRedeemed CHECK (PointsRedeemed >= 0);
END
GO
