-- =====================================================================
-- Script 05: Migrarea unei baze de date EXISTENTE la schema noua (3NF)
--
-- Se ruleaza O SINGURA DATA pe baza de date folosita pana acum, in locul
-- scripturilor 01 si 04. Dupa el se ruleaza 02_TipuriTabel.sql si
-- 03_ProceduriStocate.sql.
--
-- Ce face:
--   1. Sterge Comanda.CostTotal (valoare calculata => incalca 3NF).
--   2. Muta Utilizator.AdresaLivrare (daca exista) in tabela AdresaLivrare
--      si sterge coloana.
--   3. Sterge Utilizator.Puncte (punctele se calculeaza din comenzi, vezi
--      view-ul PuncteFidelitate din scriptul 03).
--   4. Se asigura ca exista Categorie.Tip, tabela AdresaLivrare si
--      Comanda.IdAdresaLivrare.
--   5. Rezerva stocul pentru comenzile aflate inca in lucru. Pana acum stocul
--      se scadea la livrare; de acum se scade la plasare si revine la anulare
--      (vezi AjusteazaStocComanda in 03). Fara acest pas, o comanda veche
--      anulata ar "returna" un stoc care nu fusese scazut niciodata.
--
-- RECOMANDARE: fa un backup inainte (click dreapta pe baza de date in SSMS ->
-- Tasks -> Back Up...).
--
-- Comenzile care ating coloane posibil inexistente se executa prin SQL dinamic
-- (EXEC sp_executesql), altfel SQL Server ar da eroare de compilare chiar daca
-- ramura IF nu se executa.
-- =====================================================================

USE RestaurantCarol;
GO

-- Indexul filtrat UX_AdresaLivrare_Implicita cere QUOTED_IDENTIFIER si ANSI_NULLS = ON,
-- atat la creare cat si in procedurile care scriu in AdresaLivrare (setarea se memoreaza
-- la crearea procedurii). SSMS le are ON implicit, dar utilitarul sqlcmd porneste cu
-- QUOTED_IDENTIFIER OFF; le setam explicit ca scriptul sa mearga oriunde.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

SET NOCOUNT ON;
GO

-- Sterge o coloana impreuna cu constrangerile DEFAULT / CHECK legate de ea.
CREATE OR ALTER PROCEDURE dbo.tmp_StergeColoana
    @tabela  SYSNAME,
    @coloana SYSNAME
AS
BEGIN
    IF COL_LENGTH(@tabela, @coloana) IS NULL
        RETURN;

    DECLARE @sql NVARCHAR(MAX) = N'';

    SELECT @sql += N'ALTER TABLE ' + @tabela + N' DROP CONSTRAINT ' + QUOTENAME(dc.name) + N';'
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON c.object_id = dc.parent_object_id AND c.column_id = dc.parent_column_id
    WHERE dc.parent_object_id = OBJECT_ID(@tabela) AND c.name = @coloana;

    SELECT @sql += N'ALTER TABLE ' + @tabela + N' DROP CONSTRAINT ' + QUOTENAME(cc.name) + N';'
    FROM sys.check_constraints cc
    INNER JOIN sys.columns c ON c.object_id = cc.parent_object_id AND c.column_id = cc.parent_column_id
    WHERE cc.parent_object_id = OBJECT_ID(@tabela) AND c.name = @coloana;

    SET @sql += N'ALTER TABLE ' + @tabela + N' DROP COLUMN ' + QUOTENAME(@coloana) + N';';

    EXEC sp_executesql @sql;
    PRINT N'Sters: ' + @tabela + N'.' + @coloana;
END
GO

-- ----- Categorie.Tip -----
IF COL_LENGTH(N'dbo.Categorie', N'Tip') IS NULL
BEGIN
    EXEC sp_executesql N'ALTER TABLE dbo.Categorie ADD Tip NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Categorie_Tip DEFAULT N''Mancare'';';
    EXEC sp_executesql N'UPDATE dbo.Categorie SET Tip = N''Bauturi'' WHERE Denumire LIKE N''Bautur%'';';
    PRINT N'Adaugat: Categorie.Tip';
END
GO

-- ----- Tabela AdresaLivrare -----
IF OBJECT_ID(N'dbo.AdresaLivrare', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AdresaLivrare (
        IdAdresa      INT IDENTITY(1,1) CONSTRAINT PK_AdresaLivrare PRIMARY KEY,
        IdUtilizator  INT NOT NULL,
        Adresa        NVARCHAR(500) NOT NULL,
        EsteImplicita BIT NOT NULL CONSTRAINT DF_AdresaLivrare_EsteImplicita DEFAULT 0,
        CONSTRAINT FK_AdresaLivrare_Utilizator
            FOREIGN KEY (IdUtilizator) REFERENCES dbo.Utilizator(IdUtilizator) ON DELETE CASCADE
    );
    PRINT N'Creat: tabela AdresaLivrare';
END
GO

-- ----- Comanda.IdAdresaLivrare -----
IF COL_LENGTH(N'dbo.Comanda', N'IdAdresaLivrare') IS NULL
BEGIN
    EXEC sp_executesql N'ALTER TABLE dbo.Comanda ADD IdAdresaLivrare INT NULL
        CONSTRAINT FK_Comanda_AdresaLivrare FOREIGN KEY REFERENCES dbo.AdresaLivrare(IdAdresa) ON DELETE SET NULL;';
    PRINT N'Adaugat: Comanda.IdAdresaLivrare';
END
GO

-- ----- Utilizator.AdresaLivrare -> tabela AdresaLivrare -----
IF COL_LENGTH(N'dbo.Utilizator', N'AdresaLivrare') IS NOT NULL
BEGIN
    EXEC sp_executesql N'
        INSERT INTO dbo.AdresaLivrare (IdUtilizator, Adresa, EsteImplicita)
        SELECT u.IdUtilizator, u.AdresaLivrare, 1
        FROM dbo.Utilizator u
        WHERE u.AdresaLivrare IS NOT NULL AND LEN(u.AdresaLivrare) > 0
          AND NOT EXISTS (SELECT 1 FROM dbo.AdresaLivrare a WHERE a.IdUtilizator = u.IdUtilizator);';
    EXEC dbo.tmp_StergeColoana N'dbo.Utilizator', N'AdresaLivrare';
END
GO

-- ----- Coloane calculate (incalca 3NF) -----
EXEC dbo.tmp_StergeColoana N'dbo.Comanda', N'CostTotal';
EXEC dbo.tmp_StergeColoana N'dbo.Utilizator', N'Puncte';
GO

-- ----- Cel mult o adresa implicita per utilizator -----
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_AdresaLivrare_Implicita')
BEGIN
    -- Daca exista utilizatori cu mai multe adrese implicite, se pastreaza doar prima.
    ;WITH Dubluri AS (
        SELECT IdAdresa,
               ROW_NUMBER() OVER (PARTITION BY IdUtilizator ORDER BY IdAdresa) AS Nr
        FROM dbo.AdresaLivrare
        WHERE EsteImplicita = 1
    )
    UPDATE a SET EsteImplicita = 0
    FROM dbo.AdresaLivrare a
    INNER JOIN Dubluri d ON d.IdAdresa = a.IdAdresa
    WHERE d.Nr > 1;

    CREATE UNIQUE INDEX UX_AdresaLivrare_Implicita
        ON dbo.AdresaLivrare(IdUtilizator) WHERE EsteImplicita = 1;
    PRINT N'Creat: index UX_AdresaLivrare_Implicita';
END
GO

-- ----- Rezervarea stocului pentru comenzile in lucru (pasul 5) -----
-- Conditia OBJECT_ID(...) IS NULL: procedura noua nu exista inca, deci baza
-- foloseste regula veche. La o a doua rulare a scriptului (dupa 03), pasul
-- este sarit, ca stocul sa nu fie scazut de doua ori.
IF OBJECT_ID(N'dbo.AjusteazaStocComanda', N'P') IS NULL
BEGIN
    UPDATE p
    SET p.CantitateTotala = CASE WHEN p.CantitateTotala > n.Grame
                                 THEN p.CantitateTotala - n.Grame ELSE 0 END
    FROM dbo.Preparat p
    INNER JOIN (
        SELECT IdPreparat, SUM(Grame) AS Grame
        FROM (
            SELECT pr.IdPreparat, pr.CantitatePortie * ic.Cantitate AS Grame
            FROM dbo.ItemComanda ic
            INNER JOIN dbo.Comanda c ON c.IdComanda = ic.IdComanda
            INNER JOIN dbo.Preparat pr ON pr.IdPreparat = ic.IdPreparat
            WHERE c.Stare NOT IN (N'livrata', N'anulata') AND ic.IdPreparat IS NOT NULL
            UNION ALL
            SELECT mp.IdPreparat, mp.CantitatePortie * ic.Cantitate
            FROM dbo.ItemComanda ic
            INNER JOIN dbo.Comanda c ON c.IdComanda = ic.IdComanda
            INNER JOIN dbo.MeniuPreparat mp ON mp.IdMeniu = ic.IdMeniu
            WHERE c.Stare NOT IN (N'livrata', N'anulata') AND ic.IdMeniu IS NOT NULL
        ) AS x
        GROUP BY IdPreparat
    ) AS n ON n.IdPreparat = p.IdPreparat;

    PRINT N'Stoc rezervat pentru comenzile in lucru: ' + CAST(@@ROWCOUNT AS NVARCHAR(10)) + N' preparate actualizate';
END
GO

DROP PROCEDURE dbo.tmp_StergeColoana;
GO

PRINT N'Migrare terminata. Ruleaza acum 02_TipuriTabel.sql si 03_ProceduriStocate.sql.';
GO
