-- =====================================================================
-- Script 02: Tipuri tabel (Table-Valued Parameters)
-- Permit trimiterea unei liste intregi (ex: alergenii unui preparat,
-- produsele unei comenzi) intr-un singur apel de procedura stocata.
-- Se creeaza doar daca nu exista deja (scriptul poate fi rulat de mai multe ori).
-- =====================================================================

USE RestaurantCarol;
GO

IF TYPE_ID(N'dbo.IdAlergenType') IS NULL
    CREATE TYPE dbo.IdAlergenType AS TABLE
    (
        IdAlergen INT NOT NULL
    );
GO

IF TYPE_ID(N'dbo.ItemComandaType') IS NULL
    CREATE TYPE dbo.ItemComandaType AS TABLE
    (
        IdPreparat INT NULL,
        IdMeniu    INT NULL,
        Cantitate  INT NOT NULL
    );
GO

IF TYPE_ID(N'dbo.MeniuPreparatType') IS NULL
    CREATE TYPE dbo.MeniuPreparatType AS TABLE
    (
        IdPreparat      INT NOT NULL,
        CantitatePortie DECIMAL(10,2) NOT NULL
    );
GO
