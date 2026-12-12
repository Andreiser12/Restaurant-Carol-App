-- =====================================================================
-- Script 03: View-uri si proceduri stocate
-- Folosite atat de aplicatia WPF cat si de API-ul web.
-- Toate folosesc CREATE OR ALTER, deci scriptul poate fi rulat de mai multe ori.
--
-- Coduri de eroare proprii (THROW):
--   51000 - stoc insuficient
--   51003 - adresa de livrare nu apartine utilizatorului
--   51004 - adresa nu exista sau nu apartine utilizatorului
--   52001 - preparatul nu exista
--   52002 - preparatul apare in comenzi si nu poate fi sters
--   52003 - preparatul face parte dintr-un meniu si nu poate fi sters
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

-- =====================================================================
-- VIEW-URI
-- =====================================================================

-- Punctele de fidelitate se CALCULEAZA din comenzi (nu se stocheaza => 3NF):
-- 1 punct pentru fiecare 10 lei din totalul fiecarei comenzi neanulate.
CREATE OR ALTER VIEW dbo.PuncteFidelitate
AS
    SELECT
        c.IdUtilizator,
        CAST(SUM(FLOOR((c.CostMancare + c.CostTransport - c.Discount) / 10)) AS INT) AS Puncte
    FROM dbo.Comanda c
    WHERE c.Stare <> N'anulata'
    GROUP BY c.IdUtilizator;
GO

-- Preparatul impreuna cu prima fotografie si lista de alergeni ("1,3,8").
CREATE OR ALTER VIEW dbo.PreparatDetalii
AS
    SELECT
        p.IdPreparat, p.Denumire, p.Pret, p.CantitatePortie, p.CantitateTotala,
        p.Descriere, p.Calorii, p.Grasimi, p.Carbohidrati, p.Proteine, p.Sare,
        p.IdCategorie,
        c.Denumire AS DenumireCategorie,
        (SELECT TOP 1 f.CaleFisier
           FROM dbo.Fotografie f
          WHERE f.IdPreparat = p.IdPreparat
          ORDER BY f.IdFotografie) AS PrimaCalePoza,
        (SELECT STRING_AGG(CAST(pa.IdAlergen AS NVARCHAR(10)), N',')
                WITHIN GROUP (ORDER BY pa.IdAlergen)
           FROM dbo.PreparatAlergen pa
          WHERE pa.IdPreparat = p.IdPreparat) AS IdsAlergeni
    FROM dbo.Preparat p
    INNER JOIN dbo.Categorie c ON c.IdCategorie = p.IdCategorie;
GO

-- Antetul unei comenzi impreuna cu datele clientului si adresa.
CREATE OR ALTER VIEW dbo.ComandaDetalii
AS
    SELECT
        c.IdComanda, c.CodComanda, c.IdUtilizator, c.IdAdresaLivrare,
        c.DataComanda, c.OraEstimataLivrare,
        c.CostMancare, c.CostTransport, c.Discount, c.Stare, c.IdPlataStripe,
        u.Nume    AS NumeClient,
        u.Prenume AS PrenumeClient,
        u.Telefon AS TelefonClient,
        ISNULL(a.Adresa, N'Adresa necunoscuta') AS AdresaLivrareCompleta
    FROM dbo.Comanda c
    INNER JOIN dbo.Utilizator u ON u.IdUtilizator = c.IdUtilizator
    LEFT JOIN dbo.AdresaLivrare a ON a.IdAdresa = c.IdAdresaLivrare;
GO

-- Randurile unei comenzi (preparat SAU meniu).
CREATE OR ALTER VIEW dbo.ItemComandaDetalii
AS
    SELECT
        ic.IdItemComanda, ic.IdComanda, ic.IdPreparat, ic.IdMeniu, ic.Cantitate,
        p.Denumire AS DenumirePreparat,
        m.Denumire AS DenumireMeniu
    FROM dbo.ItemComanda ic
    LEFT JOIN dbo.Preparat p ON p.IdPreparat = ic.IdPreparat
    LEFT JOIN dbo.Meniu m ON m.IdMeniu = ic.IdMeniu;
GO

-- =====================================================================
-- UTILIZATOR
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.CheckEmailExists
    @email NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Utilizator WHERE Email = @email)
        SELECT 1 AS Exista;
    ELSE
        SELECT 0 AS Exista;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddUtilizator
    @nume         NVARCHAR(100),
    @prenume      NVARCHAR(100),
    @email        NVARCHAR(200),
    @telefon      NVARCHAR(20),
    @parolaHash   NVARCHAR(500),
    @rol          NVARCHAR(20),
    @idUtilizator INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.Utilizator (Nume, Prenume, Email, Telefon, ParolaHash, Rol)
    VALUES (@nume, @prenume, @email, @telefon, @parolaHash, @rol);

    SET @idUtilizator = SCOPE_IDENTITY();
END
GO

CREATE OR ALTER PROCEDURE dbo.GetUtilizatorByEmail
    @email NVARCHAR(200)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.IdUtilizator, u.Nume, u.Prenume, u.Email, u.Telefon, u.ParolaHash, u.Rol,
           ISNULL(pf.Puncte, 0) AS Puncte
    FROM dbo.Utilizator u
    LEFT JOIN dbo.PuncteFidelitate pf ON pf.IdUtilizator = u.IdUtilizator
    WHERE u.Email = @email;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetUtilizatorById
    @idUtilizator INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.IdUtilizator, u.Nume, u.Prenume, u.Email, u.Telefon, u.ParolaHash, u.Rol,
           ISNULL(pf.Puncte, 0) AS Puncte
    FROM dbo.Utilizator u
    LEFT JOIN dbo.PuncteFidelitate pf ON pf.IdUtilizator = u.IdUtilizator
    WHERE u.IdUtilizator = @idUtilizator;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetPuncteByUtilizator
    @idUtilizator INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ISNULL((SELECT Puncte FROM dbo.PuncteFidelitate WHERE IdUtilizator = @idUtilizator), 0) AS Puncte;
END
GO

-- =====================================================================
-- CATEGORIE
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAllCategorii
AS
BEGIN
    SET NOCOUNT ON;
    SELECT IdCategorie, Denumire, Tip
    FROM dbo.Categorie
    ORDER BY IdCategorie;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetCategoriiByTip
    @tip NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT IdCategorie, Denumire, Tip
    FROM dbo.Categorie
    WHERE Tip = @tip
    ORDER BY IdCategorie;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddCategorie
    @denumire    NVARCHAR(100),
    @tip         NVARCHAR(20),
    @idCategorie INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.Categorie (Denumire, Tip) VALUES (@denumire, @tip);
    SET @idCategorie = SCOPE_IDENTITY();
END
GO

CREATE OR ALTER PROCEDURE dbo.ModifyCategorie
    @idCategorie INT,
    @denumire    NVARCHAR(100)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Categorie SET Denumire = @denumire WHERE IdCategorie = @idCategorie;
END
GO

CREATE OR ALTER PROCEDURE dbo.DeleteCategorie
    @idCategorie INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.Categorie WHERE IdCategorie = @idCategorie;
END
GO

-- =====================================================================
-- ALERGEN
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAllAlergeni
AS
BEGIN
    SET NOCOUNT ON;
    SELECT IdAlergen, Denumire FROM dbo.Alergen ORDER BY IdAlergen;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetAlergeniByPreparat
    @idPreparat INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT a.IdAlergen, a.Denumire
    FROM dbo.Alergen a
    INNER JOIN dbo.PreparatAlergen pa ON pa.IdAlergen = a.IdAlergen
    WHERE pa.IdPreparat = @idPreparat
    ORDER BY a.IdAlergen;
END
GO

-- =====================================================================
-- PREPARAT
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAllPreparate
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.PreparatDetalii ORDER BY IdCategorie, Denumire;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetPreparateByCategorie
    @idCategorie INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.PreparatDetalii WHERE IdCategorie = @idCategorie ORDER BY Denumire;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetPreparatById
    @idPreparat INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.PreparatDetalii WHERE IdPreparat = @idPreparat;
END
GO

-- Cele mai comandate preparate (numar de portii), din comenzile neanulate.
-- Se numara si portiile comandate in cadrul meniurilor.
CREATE OR ALTER PROCEDURE dbo.GetTopPreparatePopulare
    @top INT = 3
AS
BEGIN
    SET NOCOUNT ON;

    WITH Portii AS (
        SELECT ic.IdPreparat, ic.Cantitate AS NrPortii
        FROM dbo.ItemComanda ic
        INNER JOIN dbo.Comanda c ON c.IdComanda = ic.IdComanda
        WHERE ic.IdPreparat IS NOT NULL AND c.Stare <> N'anulata'
        UNION ALL
        SELECT mp.IdPreparat, ic.Cantitate
        FROM dbo.ItemComanda ic
        INNER JOIN dbo.Comanda c ON c.IdComanda = ic.IdComanda
        INNER JOIN dbo.MeniuPreparat mp ON mp.IdMeniu = ic.IdMeniu
        WHERE ic.IdMeniu IS NOT NULL AND c.Stare <> N'anulata'
    ),
    Totaluri AS (
        SELECT IdPreparat, SUM(NrPortii) AS TotalPortii
        FROM Portii
        GROUP BY IdPreparat
    )
    SELECT TOP (@top) pd.*, t.TotalPortii
    FROM Totaluri t
    INNER JOIN dbo.PreparatDetalii pd ON pd.IdPreparat = t.IdPreparat
    ORDER BY t.TotalPortii DESC, pd.Denumire;
END
GO

CREATE OR ALTER PROCEDURE dbo.CheckDenumirePreparatDuplicate
    @denumire  NVARCHAR(200),
    @idExclude INT
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM dbo.Preparat WHERE Denumire = @denumire AND IdPreparat <> @idExclude)
        SELECT 1 AS Exista;
    ELSE
        SELECT 0 AS Exista;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddPreparat
    @denumire        NVARCHAR(200),
    @pret            DECIMAL(10,2),
    @cantitatePortie DECIMAL(10,2),
    @cantitateTotala DECIMAL(10,2),
    @descriere       NVARCHAR(MAX),
    @calorii         INT,
    @grasimi         DECIMAL(5,2),
    @carbohidrati    DECIMAL(5,2),
    @proteine        DECIMAL(5,2),
    @sare            DECIMAL(5,2),
    @idCategorie     INT,
    @caleFotografie  NVARCHAR(500),
    @alergeni        dbo.IdAlergenType READONLY,
    @idPreparat      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        INSERT INTO dbo.Preparat (Denumire, Pret, CantitatePortie, CantitateTotala, Descriere,
                                  Calorii, Grasimi, Carbohidrati, Proteine, Sare, IdCategorie)
        VALUES (@denumire, @pret, @cantitatePortie, @cantitateTotala, @descriere,
                @calorii, @grasimi, @carbohidrati, @proteine, @sare, @idCategorie);

        SET @idPreparat = SCOPE_IDENTITY();

        IF @caleFotografie IS NOT NULL AND LEN(@caleFotografie) > 0
            INSERT INTO dbo.Fotografie (IdPreparat, CaleFisier) VALUES (@idPreparat, @caleFotografie);

        INSERT INTO dbo.PreparatAlergen (IdPreparat, IdAlergen)
        SELECT DISTINCT @idPreparat, IdAlergen FROM @alergeni;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- @actiunePoza: 'pastreaza' | 'sterge' | 'inlocuieste'
-- @cantitateTotala este optional (NULL = stocul nu se modifica), pentru
-- compatibilitate cu aplicatia WPF care actualizeaza stocul separat.
CREATE OR ALTER PROCEDURE dbo.UpdatePreparat
    @idPreparat      INT,
    @denumire        NVARCHAR(200),
    @pret            DECIMAL(10,2),
    @cantitatePortie DECIMAL(10,2),
    @descriere       NVARCHAR(MAX),
    @calorii         INT,
    @grasimi         DECIMAL(5,2),
    @carbohidrati    DECIMAL(5,2),
    @proteine        DECIMAL(5,2),
    @sare            DECIMAL(5,2),
    @idCategorie     INT,
    @caleFotografie  NVARCHAR(500),
    @actiunePoza     NVARCHAR(20),
    @alergeni        dbo.IdAlergenType READONLY,
    @cantitateTotala DECIMAL(10,2) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Preparat WHERE IdPreparat = @idPreparat)
        THROW 52001, N'Preparatul nu exista.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        UPDATE dbo.Preparat
        SET Denumire        = @denumire,
            Pret            = @pret,
            CantitatePortie = @cantitatePortie,
            CantitateTotala = ISNULL(@cantitateTotala, CantitateTotala),
            Descriere       = @descriere,
            Calorii         = @calorii,
            Grasimi         = @grasimi,
            Carbohidrati    = @carbohidrati,
            Proteine        = @proteine,
            Sare            = @sare,
            IdCategorie     = @idCategorie
        WHERE IdPreparat = @idPreparat;

        IF @actiunePoza IN (N'sterge', N'inlocuieste')
            DELETE FROM dbo.Fotografie WHERE IdPreparat = @idPreparat;

        IF @actiunePoza = N'inlocuieste' AND @caleFotografie IS NOT NULL AND LEN(@caleFotografie) > 0
            INSERT INTO dbo.Fotografie (IdPreparat, CaleFisier) VALUES (@idPreparat, @caleFotografie);

        DELETE FROM dbo.PreparatAlergen WHERE IdPreparat = @idPreparat;
        INSERT INTO dbo.PreparatAlergen (IdPreparat, IdAlergen)
        SELECT DISTINCT @idPreparat, IdAlergen FROM @alergeni;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.UpdateStocPreparat
    @idPreparat      INT,
    @cantitateTotala DECIMAL(10,2)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Preparat SET CantitateTotala = @cantitateTotala WHERE IdPreparat = @idPreparat;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetPreparateStocRedus
    @prag INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.PreparatDetalii
    WHERE CantitateTotala <= @prag
    ORDER BY CantitateTotala;
END
GO

-- Intoarce prin @calePozaDeStersOutput calea fotografiei, ca aplicatia
-- sa poata sterge si fisierul de pe disc.
CREATE OR ALTER PROCEDURE dbo.DeletePreparat
    @idPreparat            INT,
    @calePozaDeStersOutput NVARCHAR(500) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Preparat WHERE IdPreparat = @idPreparat)
        THROW 52001, N'Preparatul nu exista.', 1;

    IF EXISTS (SELECT 1 FROM dbo.ItemComanda WHERE IdPreparat = @idPreparat)
        THROW 52002, N'Preparatul apare in comenzi existente si nu poate fi sters.', 1;

    IF EXISTS (SELECT 1 FROM dbo.MeniuPreparat WHERE IdPreparat = @idPreparat)
        THROW 52003, N'Preparatul face parte dintr-un meniu si nu poate fi sters.', 1;

    SELECT TOP 1 @calePozaDeStersOutput = CaleFisier
    FROM dbo.Fotografie
    WHERE IdPreparat = @idPreparat
    ORDER BY IdFotografie;

    -- Fotografie si PreparatAlergen se sterg automat (ON DELETE CASCADE).
    DELETE FROM dbo.Preparat WHERE IdPreparat = @idPreparat;
END
GO

-- =====================================================================
-- ADRESE DE LIVRARE
-- Parametrul optional @idUtilizator verifica proprietarul adresei
-- (folosit de API ca un client sa nu poata modifica adresele altcuiva).
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetAdreseByUtilizator
    @idUtilizator INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT IdAdresa, IdUtilizator, Adresa, EsteImplicita
    FROM dbo.AdresaLivrare
    WHERE IdUtilizator = @idUtilizator
    ORDER BY EsteImplicita DESC, IdAdresa;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetAdresaImplicita
    @idUtilizator INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP 1 IdAdresa, IdUtilizator, Adresa, EsteImplicita
    FROM dbo.AdresaLivrare
    WHERE IdUtilizator = @idUtilizator
    ORDER BY EsteImplicita DESC, IdAdresa;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddAdresa
    @idUtilizator  INT,
    @adresa        NVARCHAR(500),
    @esteImplicita BIT,
    @idAdresa      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    -- Prima adresa a unui utilizator devine automat implicita.
    IF NOT EXISTS (SELECT 1 FROM dbo.AdresaLivrare WHERE IdUtilizator = @idUtilizator)
        SET @esteImplicita = 1;

    IF @esteImplicita = 1
        UPDATE dbo.AdresaLivrare SET EsteImplicita = 0
        WHERE IdUtilizator = @idUtilizator AND EsteImplicita = 1;

    INSERT INTO dbo.AdresaLivrare (IdUtilizator, Adresa, EsteImplicita)
    VALUES (@idUtilizator, @adresa, @esteImplicita);

    SET @idAdresa = SCOPE_IDENTITY();

    COMMIT TRANSACTION;
END
GO

CREATE OR ALTER PROCEDURE dbo.ModifyAdresa
    @idAdresa     INT,
    @adresa       NVARCHAR(500),
    @idUtilizator INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.AdresaLivrare
                   WHERE IdAdresa = @idAdresa
                     AND (@idUtilizator IS NULL OR IdUtilizator = @idUtilizator))
        THROW 51004, N'Adresa nu exista.', 1;

    UPDATE dbo.AdresaLivrare SET Adresa = @adresa WHERE IdAdresa = @idAdresa;
END
GO

CREATE OR ALTER PROCEDURE dbo.SetAdresaImplicita
    @idAdresa     INT,
    @idUtilizator INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @proprietar INT;
    SELECT @proprietar = IdUtilizator FROM dbo.AdresaLivrare WHERE IdAdresa = @idAdresa;

    IF @proprietar IS NULL OR (@idUtilizator IS NOT NULL AND @proprietar <> @idUtilizator)
        THROW 51004, N'Adresa nu exista.', 1;

    BEGIN TRANSACTION;
    UPDATE dbo.AdresaLivrare SET EsteImplicita = 0
    WHERE IdUtilizator = @proprietar AND EsteImplicita = 1;

    UPDATE dbo.AdresaLivrare SET EsteImplicita = 1 WHERE IdAdresa = @idAdresa;
    COMMIT TRANSACTION;
END
GO

CREATE OR ALTER PROCEDURE dbo.DeleteAdresa
    @idAdresa     INT,
    @idUtilizator INT = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @proprietar INT, @eraImplicita BIT;
    SELECT @proprietar = IdUtilizator, @eraImplicita = EsteImplicita
    FROM dbo.AdresaLivrare WHERE IdAdresa = @idAdresa;

    IF @proprietar IS NULL OR (@idUtilizator IS NOT NULL AND @proprietar <> @idUtilizator)
        THROW 51004, N'Adresa nu exista.', 1;

    BEGIN TRANSACTION;

    -- Comenzile vechi pastreaza istoricul (IdAdresaLivrare devine NULL - ON DELETE SET NULL).
    DELETE FROM dbo.AdresaLivrare WHERE IdAdresa = @idAdresa;

    -- Daca s-a sters adresa implicita, urmatoarea adresa devine implicita.
    IF @eraImplicita = 1
        UPDATE TOP (1) dbo.AdresaLivrare SET EsteImplicita = 1
        WHERE IdUtilizator = @proprietar;

    COMMIT TRANSACTION;
END
GO

-- =====================================================================
-- MENIURI (combo)
-- =====================================================================

CREATE OR ALTER PROCEDURE dbo.GetMeniuriByCategorie
    @idCategorie INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT m.IdMeniu, m.Denumire, m.IdCategorie
    FROM dbo.Meniu m
    WHERE m.IdCategorie = @idCategorie
    ORDER BY m.Denumire;

    SELECT mp.IdMeniu, mp.IdPreparat, mp.CantitatePortie,
           p.Denumire, p.Pret, p.CantitatePortie AS CantitatePortiePreparat, p.CantitateTotala
    FROM dbo.MeniuPreparat mp
    INNER JOIN dbo.Meniu m ON m.IdMeniu = mp.IdMeniu
    INNER JOIN dbo.Preparat p ON p.IdPreparat = mp.IdPreparat
    WHERE m.IdCategorie = @idCategorie;
END
GO

CREATE OR ALTER PROCEDURE dbo.AddMeniu
    @denumire    NVARCHAR(200),
    @idCategorie INT,
    @componente  dbo.MeniuPreparatType READONLY,
    @idMeniu     INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRANSACTION;

    INSERT INTO dbo.Meniu (Denumire, IdCategorie) VALUES (@denumire, @idCategorie);
    SET @idMeniu = SCOPE_IDENTITY();

    INSERT INTO dbo.MeniuPreparat (IdMeniu, IdPreparat, CantitatePortie)
    SELECT @idMeniu, IdPreparat, CantitatePortie FROM @componente;

    COMMIT TRANSACTION;
END
GO

-- =====================================================================
-- COMENZI
-- Procedurile care intorc comenzi au doua seturi de rezultate:
--   1) antetele comenzilor   2) randurile (produsele) comenzilor
-- =====================================================================

-- ============================================================================
-- STOCUL SI COMENZILE
-- Regula (invariant): fiecare comanda care NU este anulata are stocul ei rezervat.
--   * plasare                      -> stocul se scade (rezervare);
--   * anulare                      -> stocul se adauga inapoi;
--   * reactivarea unei comenzi anulate (posibila din WPF) -> se rezerva din nou;
--   * livrare / alte schimbari     -> stocul nu se mai modifica.
-- De ce nu "scadem la livrare", ca inainte: verificarea de la plasare compara
-- cererea cu stocul curent, dar ignora comenzile neconfirmate inca. Doua comenzi
-- de cate 10 portii puteau trece amandoua cand stocul ajungea pentru 10.
-- In plus, trecerea livrata -> inregistrata -> livrata scadea stocul de doua ori.
-- CantitateTotala inseamna acum "stoc disponibil pentru comenzi noi".
-- ============================================================================
CREATE OR ALTER PROCEDURE dbo.AjusteazaStocComanda
    @idComanda INT,
    @directie  INT   -- -1 = rezerva (scade stocul), +1 = elibereaza (adauga inapoi)
AS
BEGIN
    SET NOCOUNT ON;

    IF @@TRANCOUNT = 0
        THROW 51020, N'AjusteazaStocComanda trebuie apelata in interiorul unei tranzactii.', 1;
    IF @directie NOT IN (-1, 1)
        THROW 51021, N'Directia trebuie sa fie -1 sau 1.', 1;

    -- Necesarul total per preparat: comandat direct + continut in meniuri.
    -- Se agrega inainte de UPDATE: un UPDATE cu JOIN care gaseste mai multe randuri
    -- pentru acelasi preparat aplica doar unul dintre ele.
    DECLARE @necesar TABLE (IdPreparat INT PRIMARY KEY, Grame DECIMAL(12,2) NOT NULL);
    INSERT INTO @necesar (IdPreparat, Grame)
    SELECT IdPreparat, SUM(Grame)
    FROM (
        SELECT pr.IdPreparat, pr.CantitatePortie * ic.Cantitate AS Grame
        FROM dbo.ItemComanda ic
        INNER JOIN dbo.Preparat pr ON pr.IdPreparat = ic.IdPreparat
        WHERE ic.IdComanda = @idComanda AND ic.IdPreparat IS NOT NULL
        UNION ALL
        SELECT mp.IdPreparat, mp.CantitatePortie * ic.Cantitate
        FROM dbo.ItemComanda ic
        INNER JOIN dbo.MeniuPreparat mp ON mp.IdMeniu = ic.IdMeniu
        WHERE ic.IdComanda = @idComanda AND ic.IdMeniu IS NOT NULL
    ) AS x
    GROUP BY IdPreparat;

    -- UPDLOCK pastreaza blocate randurile citite pana la sfarsitul tranzactiei.
    -- O a doua comanda simultana pentru aceleasi preparate asteapta aici pana
    -- se termina prima, apoi citeste stocul deja scazut. Fara blocare, ambele
    -- ar citi acelasi stoc si ar trece amandoua de verificare.
    DECLARE @stoc TABLE (IdPreparat INT PRIMARY KEY, Denumire NVARCHAR(200), Disponibil DECIMAL(12,2), Necesar DECIMAL(12,2));
    INSERT INTO @stoc (IdPreparat, Denumire, Disponibil, Necesar)
    SELECT p.IdPreparat, p.Denumire, p.CantitateTotala, n.Grame
    FROM dbo.Preparat p WITH (UPDLOCK, ROWLOCK)
    INNER JOIN @necesar n ON n.IdPreparat = p.IdPreparat;

    IF @directie = -1
    BEGIN
        DECLARE @denumire NVARCHAR(200), @msg NVARCHAR(500);
        SELECT TOP 1 @denumire = Denumire FROM @stoc WHERE Disponibil < Necesar ORDER BY Denumire;
        IF @denumire IS NOT NULL
        BEGIN
            SET @msg = N'Stoc insuficient pentru preparatul: ' + @denumire;
            THROW 51000, @msg, 1;
        END
    END

    UPDATE p
    SET p.CantitateTotala = p.CantitateTotala + @directie * n.Grame
    FROM dbo.Preparat p
    INNER JOIN @necesar n ON n.IdPreparat = p.IdPreparat;
END
GO

CREATE OR ALTER PROCEDURE dbo.PlaseazaComanda
    @idUtilizator       INT,
    @idAdresaLivrare    INT,
    @codComanda         NVARCHAR(20),
    @oraEstimataLivrare DATETIME,
    @costMancare        DECIMAL(10,2),
    @costTransport      DECIMAL(10,2),
    @discount           DECIMAL(10,2),
    @itemeComanda       dbo.ItemComandaType READONLY,
    @idComanda          INT OUTPUT,
    @idPlataStripe      NVARCHAR(255) = NULL   -- NULL = plata la livrare
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM @itemeComanda)
            THROW 51001, N'Comanda nu contine niciun produs.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.AdresaLivrare
                       WHERE IdAdresa = @idAdresaLivrare AND IdUtilizator = @idUtilizator)
            THROW 51003, N'Adresa de livrare nu apartine utilizatorului.', 1;

        INSERT INTO dbo.Comanda (CodComanda, IdUtilizator, IdAdresaLivrare, DataComanda,
                                 OraEstimataLivrare, Stare, CostMancare, CostTransport, Discount, IdPlataStripe)
        VALUES (@codComanda, @idUtilizator, @idAdresaLivrare, GETDATE(),
                @oraEstimataLivrare, N'inregistrata', @costMancare, @costTransport, @discount, @idPlataStripe);

        SET @idComanda = SCOPE_IDENTITY();

        INSERT INTO dbo.ItemComanda (IdComanda, IdPreparat, IdMeniu, Cantitate)
        SELECT @idComanda, IdPreparat, IdMeniu, Cantitate FROM @itemeComanda;

        -- Rezerva stocul. Daca nu ajunge, THROW 51000 anuleaza toata tranzactia,
        -- deci dispar si randurile din Comanda / ItemComanda inserate mai sus.
        EXEC dbo.AjusteazaStocComanda @idComanda = @idComanda, @directie = -1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

-- Comanda creata pentru o plata online (sau NULL daca plata nu a fost inca transformata in comanda).
CREATE OR ALTER PROCEDURE dbo.GetIdComandaByPlata
    @idPlataStripe NVARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT IdComanda FROM dbo.Comanda WHERE IdPlataStripe = @idPlataStripe;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetComandaById
    @idComanda INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.ComandaDetalii WHERE IdComanda = @idComanda;
    SELECT * FROM dbo.ItemComandaDetalii WHERE IdComanda = @idComanda;
END
GO

CREATE OR ALTER PROCEDURE dbo.GetComenziManager
    @doarActive BIT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT * FROM dbo.ComandaDetalii
    WHERE @doarActive = 0 OR Stare NOT IN (N'livrata', N'anulata')
    ORDER BY DataComanda DESC;

    SELECT icd.*
    FROM dbo.ItemComandaDetalii icd
    INNER JOIN dbo.Comanda c ON c.IdComanda = icd.IdComanda
    WHERE @doarActive = 0 OR c.Stare NOT IN (N'livrata', N'anulata');
END
GO

CREATE OR ALTER PROCEDURE dbo.GetComenziClient
    @idUtilizator INT,
    @doarActive   BIT = 0
AS
BEGIN
    SET NOCOUNT ON;

    SELECT * FROM dbo.ComandaDetalii
    WHERE IdUtilizator = @idUtilizator
      AND (@doarActive = 0 OR Stare NOT IN (N'livrata', N'anulata'))
    ORDER BY DataComanda DESC;

    SELECT icd.*
    FROM dbo.ItemComandaDetalii icd
    INNER JOIN dbo.Comanda c ON c.IdComanda = icd.IdComanda
    WHERE c.IdUtilizator = @idUtilizator
      AND (@doarActive = 0 OR c.Stare NOT IN (N'livrata', N'anulata'));
END
GO

CREATE OR ALTER PROCEDURE dbo.GetComenziLivrator
AS
BEGIN
    SET NOCOUNT ON;

    SELECT * FROM dbo.ComandaDetalii
    WHERE Stare = N'a plecat la client'
    ORDER BY DataComanda DESC;

    SELECT icd.*
    FROM dbo.ItemComandaDetalii icd
    INNER JOIN dbo.Comanda c ON c.IdComanda = icd.IdComanda
    WHERE c.Stare = N'a plecat la client';
END
GO

-- Schimba starea; la anulare elibereaza stocul rezervat (vezi AjusteazaStocComanda).
CREATE OR ALTER PROCEDURE dbo.UpdateStareComanda
    @idComanda INT,
    @nouaStare NVARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @stareVeche NVARCHAR(30);

    BEGIN TRY
        BEGIN TRANSACTION;

        -- UPDLOCK: doua cereri simultane pentru aceeasi comanda se executa pe rand,
        -- deci stocul nu poate fi eliberat de doua ori.
        SELECT @stareVeche = Stare
        FROM dbo.Comanda WITH (UPDLOCK, ROWLOCK)
        WHERE IdComanda = @idComanda;

        IF @stareVeche IS NULL
            THROW 51010, N'Comanda nu exista.', 1;

        IF @stareVeche <> @nouaStare
        BEGIN
            UPDATE dbo.Comanda SET Stare = @nouaStare WHERE IdComanda = @idComanda;

            IF @stareVeche <> N'anulata' AND @nouaStare = N'anulata'
                EXEC dbo.AjusteazaStocComanda @idComanda = @idComanda, @directie = 1;   -- portiile revin in meniu
            ELSE IF @stareVeche = N'anulata' AND @nouaStare <> N'anulata'
                EXEC dbo.AjusteazaStocComanda @idComanda = @idComanda, @directie = -1;  -- comanda reactivata
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

CREATE OR ALTER PROCEDURE dbo.GetNrComenziClientInInterval
    @idUtilizator INT,
    @zile         INT
AS
BEGIN
    SET NOCOUNT ON;
    -- Numaram doar comenzile LIVRATE. Daca am numara si comenzile inca neconfirmate,
    -- cineva ar putea plasa 3 comenzi, ar primi reducerea la a 4-a, apoi le-ar anula pe primele 3.
    SELECT COUNT(*) AS NrComenzi
    FROM dbo.Comanda
    WHERE IdUtilizator = @idUtilizator
      AND Stare = N'livrata'
      AND DataComanda >= DATEADD(DAY, -@zile, GETDATE());
END
GO
