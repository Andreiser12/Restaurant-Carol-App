-- =====================================================================
-- Script 06: Plata online cu Stripe
--
-- Adauga coloana Comanda.IdPlataStripe (id-ul sesiunii Stripe Checkout).
-- Se ruleaza O SINGURA DATA pe o baza de date existenta, apoi se ruleaza
-- din nou 03_ProceduriStocate.sql. O baza noua (scriptul 01) are deja coloana.
-- Scriptul poate fi rulat de mai multe ori fara efecte nedorite.
-- =====================================================================

USE RestaurantCarol;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH(N'dbo.Comanda', N'IdPlataStripe') IS NULL
BEGIN
    ALTER TABLE dbo.Comanda ADD IdPlataStripe NVARCHAR(255) NULL;
    PRINT N'Adaugat: dbo.Comanda.IdPlataStripe';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Comanda_IdPlataStripe' AND object_id = OBJECT_ID(N'dbo.Comanda'))
BEGIN
    CREATE UNIQUE INDEX UX_Comanda_IdPlataStripe ON dbo.Comanda(IdPlataStripe) WHERE IdPlataStripe IS NOT NULL;
    PRINT N'Creat: index UX_Comanda_IdPlataStripe';
END
GO

PRINT N'Gata. Ruleaza acum 03_ProceduriStocate.sql.';
GO
