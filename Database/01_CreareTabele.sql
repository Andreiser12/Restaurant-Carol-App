-- =====================================================================
-- Script 01: Crearea bazei de date si a tabelelor (3NF)
-- Ordinea de rulare: 01 -> 02 -> 03 -> 04
-- Pentru o baza de date EXISTENTA (creata cu scripturile vechi) se ruleaza
-- in schimb 05_MigrareBazaExistenta.sql, apoi 02 si 03.
--
-- Note despre normalizare (3NF):
--  * Comanda NU mai are coloana CostTotal: ea se calcula din
--    CostMancare + CostTransport - Discount (alte coloane non-cheie din
--    acelasi rand) => dependenta tranzitiva => incalca 3NF.
--    Totalul se calculeaza la citire.
--  * Utilizator NU mai are coloana Puncte: punctele se deduc din comenzi
--    (vezi view-ul PuncteFidelitate din scriptul 03).
--  * Utilizator NU mai are coloana AdresaLivrare: un utilizator poate avea
--    mai multe adrese => tabela separata AdresaLivrare (relatie 1:N).
--  * CostMancare / CostTransport / Discount raman stocate: sunt valorile
--    "fotografiate" la momentul comenzii. Pretul unui preparat se poate
--    schimba ulterior, deci ele NU depind functional de Preparat.Pret.
-- =====================================================================

IF DB_ID(N'RestaurantCarol') IS NULL
    CREATE DATABASE RestaurantCarol;
GO

USE RestaurantCarol;
GO

-- Indexul filtrat UX_AdresaLivrare_Implicita cere QUOTED_IDENTIFIER si ANSI_NULLS = ON,
-- atat la creare cat si in procedurile care scriu in AdresaLivrare (setarea se memoreaza
-- la crearea procedurii). SSMS le are ON implicit, dar utilitarul sqlcmd porneste cu
-- QUOTED_IDENTIFIER OFF; le setam explicit ca scriptul sa mearga oriunde.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

CREATE TABLE Categorie (
    IdCategorie INT IDENTITY(1,1) CONSTRAINT PK_Categorie PRIMARY KEY,
    Denumire    NVARCHAR(100) NOT NULL CONSTRAINT UQ_Categorie_Denumire UNIQUE,
    Tip         NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Categorie_Tip CHECK (Tip IN (N'Mancare', N'Bauturi'))
);
GO

CREATE TABLE Alergen (
    IdAlergen INT IDENTITY(1,1) CONSTRAINT PK_Alergen PRIMARY KEY,
    Denumire  NVARCHAR(100) NOT NULL CONSTRAINT UQ_Alergen_Denumire UNIQUE
);
GO

CREATE TABLE Utilizator (
    IdUtilizator INT IDENTITY(1,1) CONSTRAINT PK_Utilizator PRIMARY KEY,
    Nume         NVARCHAR(100) NOT NULL,
    Prenume      NVARCHAR(100) NOT NULL,
    Email        NVARCHAR(200) NOT NULL CONSTRAINT UQ_Utilizator_Email UNIQUE,
    Telefon      NVARCHAR(20)  NULL,
    ParolaHash   NVARCHAR(500) NOT NULL,
    Rol          NVARCHAR(20)  NOT NULL
        CONSTRAINT CK_Utilizator_Rol CHECK (Rol IN (N'Client', N'Bucatar', N'Livrator', N'Manager'))
);
GO

CREATE TABLE AdresaLivrare (
    IdAdresa      INT IDENTITY(1,1) CONSTRAINT PK_AdresaLivrare PRIMARY KEY,
    IdUtilizator  INT NOT NULL,
    Adresa        NVARCHAR(500) NOT NULL,
    EsteImplicita BIT NOT NULL CONSTRAINT DF_AdresaLivrare_EsteImplicita DEFAULT 0,
    CONSTRAINT FK_AdresaLivrare_Utilizator
        FOREIGN KEY (IdUtilizator) REFERENCES Utilizator(IdUtilizator) ON DELETE CASCADE
);
GO

-- Un utilizator poate avea cel mult o adresa implicita (index unic filtrat).
CREATE UNIQUE INDEX UX_AdresaLivrare_Implicita
    ON AdresaLivrare(IdUtilizator) WHERE EsteImplicita = 1;
GO

CREATE TABLE Preparat (
    IdPreparat      INT IDENTITY(1,1) CONSTRAINT PK_Preparat PRIMARY KEY,
    Denumire        NVARCHAR(200) NOT NULL CONSTRAINT UQ_Preparat_Denumire UNIQUE,
    Pret            DECIMAL(10,2) NOT NULL CONSTRAINT CK_Preparat_Pret CHECK (Pret > 0),
    CantitatePortie DECIMAL(10,2) NOT NULL CONSTRAINT CK_Preparat_CantitatePortie CHECK (CantitatePortie > 0),
    CantitateTotala DECIMAL(10,2) NOT NULL
        CONSTRAINT DF_Preparat_CantitateTotala DEFAULT 0
        CONSTRAINT CK_Preparat_CantitateTotala CHECK (CantitateTotala >= 0),
    Descriere       NVARCHAR(MAX) NULL,
    Calorii         INT NULL,
    Grasimi         DECIMAL(5,2) NULL,
    Carbohidrati    DECIMAL(5,2) NULL,
    Proteine        DECIMAL(5,2) NULL,
    Sare            DECIMAL(5,2) NULL,
    IdCategorie     INT NOT NULL,
    CONSTRAINT FK_Preparat_Categorie
        FOREIGN KEY (IdCategorie) REFERENCES Categorie(IdCategorie)
);
GO

CREATE TABLE Meniu (
    IdMeniu     INT IDENTITY(1,1) CONSTRAINT PK_Meniu PRIMARY KEY,
    Denumire    NVARCHAR(200) NOT NULL,
    IdCategorie INT NOT NULL,
    CONSTRAINT FK_Meniu_Categorie
        FOREIGN KEY (IdCategorie) REFERENCES Categorie(IdCategorie)
);
GO

CREATE TABLE Fotografie (
    IdFotografie INT IDENTITY(1,1) CONSTRAINT PK_Fotografie PRIMARY KEY,
    IdPreparat   INT NOT NULL,
    CaleFisier   NVARCHAR(500) NOT NULL,
    CONSTRAINT FK_Fotografie_Preparat
        FOREIGN KEY (IdPreparat) REFERENCES Preparat(IdPreparat) ON DELETE CASCADE
);
GO

CREATE TABLE PreparatAlergen (
    IdPreparat INT NOT NULL,
    IdAlergen  INT NOT NULL,
    CONSTRAINT PK_PreparatAlergen PRIMARY KEY (IdPreparat, IdAlergen),
    CONSTRAINT FK_PreparatAlergen_Preparat
        FOREIGN KEY (IdPreparat) REFERENCES Preparat(IdPreparat) ON DELETE CASCADE,
    CONSTRAINT FK_PreparatAlergen_Alergen
        FOREIGN KEY (IdAlergen) REFERENCES Alergen(IdAlergen) ON DELETE CASCADE
);
GO

CREATE TABLE MeniuPreparat (
    IdMeniu         INT NOT NULL,
    IdPreparat      INT NOT NULL,
    CantitatePortie DECIMAL(10,2) NOT NULL CONSTRAINT CK_MeniuPreparat_CantitatePortie CHECK (CantitatePortie > 0),
    CONSTRAINT PK_MeniuPreparat PRIMARY KEY (IdMeniu, IdPreparat),
    CONSTRAINT FK_MeniuPreparat_Meniu
        FOREIGN KEY (IdMeniu) REFERENCES Meniu(IdMeniu) ON DELETE CASCADE,
    CONSTRAINT FK_MeniuPreparat_Preparat
        FOREIGN KEY (IdPreparat) REFERENCES Preparat(IdPreparat)
);
GO

CREATE TABLE Comanda (
    IdComanda          INT IDENTITY(1,1) CONSTRAINT PK_Comanda PRIMARY KEY,
    CodComanda         NVARCHAR(20) NOT NULL CONSTRAINT UQ_Comanda_CodComanda UNIQUE,
    IdUtilizator       INT NOT NULL,
    -- NULL daca adresa a fost stearsa ulterior de client (istoricul comenzii ramane).
    IdAdresaLivrare    INT NULL,
    DataComanda        DATETIME NOT NULL CONSTRAINT DF_Comanda_DataComanda DEFAULT GETDATE(),
    OraEstimataLivrare DATETIME NULL,
    Stare              NVARCHAR(30) NOT NULL
        CONSTRAINT DF_Comanda_Stare DEFAULT N'inregistrata'
        CONSTRAINT CK_Comanda_Stare CHECK (Stare IN (N'inregistrata', N'se pregateste', N'a plecat la client', N'livrata', N'anulata')),
    CostMancare        DECIMAL(10,2) NOT NULL CONSTRAINT CK_Comanda_CostMancare CHECK (CostMancare >= 0),
    CostTransport      DECIMAL(10,2) NOT NULL CONSTRAINT CK_Comanda_CostTransport CHECK (CostTransport >= 0),
    Discount           DECIMAL(10,2) NOT NULL CONSTRAINT CK_Comanda_Discount CHECK (Discount >= 0),
    -- Id-ul sesiunii de plata Stripe; NULL = plata numerar la livrare.
    IdPlataStripe      NVARCHAR(255) NULL,
    CONSTRAINT FK_Comanda_Utilizator
        FOREIGN KEY (IdUtilizator) REFERENCES Utilizator(IdUtilizator),
    CONSTRAINT FK_Comanda_AdresaLivrare
        FOREIGN KEY (IdAdresaLivrare) REFERENCES AdresaLivrare(IdAdresa) ON DELETE SET NULL
);
GO

-- O plata online poate corespunde unei singure comenzi (protectie la confirmarea dubla).
CREATE UNIQUE INDEX UX_Comanda_IdPlataStripe ON Comanda(IdPlataStripe) WHERE IdPlataStripe IS NOT NULL;
GO

CREATE TABLE ItemComanda (
    IdItemComanda INT IDENTITY(1,1) CONSTRAINT PK_ItemComanda PRIMARY KEY,
    IdComanda     INT NOT NULL,
    IdPreparat    INT NULL,
    IdMeniu       INT NULL,
    Cantitate     INT NOT NULL CONSTRAINT CK_ItemComanda_Cantitate CHECK (Cantitate > 0),
    CONSTRAINT FK_ItemComanda_Comanda
        FOREIGN KEY (IdComanda) REFERENCES Comanda(IdComanda) ON DELETE CASCADE,
    CONSTRAINT FK_ItemComanda_Preparat
        FOREIGN KEY (IdPreparat) REFERENCES Preparat(IdPreparat),
    CONSTRAINT FK_ItemComanda_Meniu
        FOREIGN KEY (IdMeniu) REFERENCES Meniu(IdMeniu),
    -- Un rand de comanda contine fie un preparat, fie un meniu (exact unul).
    CONSTRAINT CK_ItemComanda_PreparatSauMeniu CHECK (
        (IdPreparat IS NOT NULL AND IdMeniu IS NULL) OR
        (IdPreparat IS NULL AND IdMeniu IS NOT NULL)
    )
);
GO
