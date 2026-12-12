-- =====================================================================
-- Script 04: Date de test
-- Se ruleaza pe o baza de date NOUA, dupa scripturile 01, 02 si 03.
--
-- Conturi de test (parolele sunt stocate doar ca hash BCrypt):
--   Client   : ion.popescu@test.ro    / Client123!
--   Bucatar  : maria.ionescu@carol.ro / Bucatar123!
--   Manager  : manager@carol.ro       / Manager123!
--   Livrator : george@livrator.com    / livrator
--   Livrator : dan@livrator.com       / livrator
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

-- ===== CATEGORII =====
INSERT INTO Categorie (Denumire, Tip) VALUES
    (N'Mic Dejun', N'Mancare'),
    (N'Starter', N'Mancare'),
    (N'Salate', N'Mancare'),
    (N'Ciorbe', N'Mancare'),
    (N'Finger Food', N'Mancare'),
    (N'Preparate din carne de pasare', N'Mancare'),
    (N'Preparate din carne de porc', N'Mancare'),
    (N'Meniu Turcesc', N'Mancare'),
    (N'Produse Traditionale', N'Mancare'),
    (N'Peste si Fructe de Mare', N'Mancare'),
    (N'Pasta & More', N'Mancare'),
    (N'Garnituri', N'Mancare'),
    (N'Salate de insotire', N'Mancare'),
    (N'Desert', N'Mancare'),
    (N'Pizza', N'Mancare'),
    (N'Extra', N'Mancare'),
    (N'Bauturi', N'Bauturi');
GO

-- ===== ALERGENI =====
INSERT INTO Alergen (Denumire) VALUES
    (N'Gluten'), (N'Oua'), (N'Lapte'), (N'Telina'), (N'Mustar'), (N'Susan'), (N'Soia'),
    (N'Peste'), (N'Crustacee'), (N'Moluste'), (N'Arahide'),
    (N'Fructe cu coaja lemnoasa'), (N'Sulfati'), (N'Lupin');
GO

-- ===== PREPARATE (cu alergeni si fotografii, adaugate prin procedura AddPreparat) =====
DECLARE @id INT;
DECLARE @alergeni dbo.IdAlergenType;

DELETE FROM @alergeni;
INSERT INTO @alergeni SELECT IdAlergen FROM Alergen WHERE Denumire IN (N'Oua', N'Lapte', N'Telina');
EXEC AddPreparat @denumire = N'Ciorba de pui a la grec', @pret = 28.50, @cantitatePortie = 380, @cantitateTotala = 5000,
    @descriere = N'Ciorba de pui cu smantana, ou, legume, orez jasmine, lamaie',
    @calorii = 300, @grasimi = 18.0, @carbohidrati = 15.0, @proteine = 20.0, @sare = 2.1,
    @idCategorie = 4, @caleFotografie = N'/Images/ciorbadepui.png', @alergeni = @alergeni, @idPreparat = @id OUTPUT;

DELETE FROM @alergeni;
INSERT INTO @alergeni SELECT IdAlergen FROM Alergen WHERE Denumire IN (N'Lapte');
EXEC AddPreparat @denumire = N'Salata greceasca', @pret = 24.00, @cantitatePortie = 350, @cantitateTotala = 3000,
    @descriere = N'Rosii, castraveti, ardei, ceapa rosie, masline, branza feta, ulei de masline',
    @calorii = 280, @grasimi = 22.0, @carbohidrati = 12.0, @proteine = 8.0, @sare = 1.8,
    @idCategorie = 3, @caleFotografie = N'/Images/salatagreceasca.png', @alergeni = @alergeni, @idPreparat = @id OUTPUT;

DELETE FROM @alergeni;
EXEC AddPreparat @denumire = N'Piept de pui la gratar', @pret = 32.00, @cantitatePortie = 250, @cantitateTotala = 4000,
    @descriere = N'Piept de pui marinat, condimente, servit cu garnitura la alegere',
    @calorii = 320, @grasimi = 8.0, @carbohidrati = 2.0, @proteine = 45.0, @sare = 1.5,
    @idCategorie = 6, @caleFotografie = N'/Images/pieptdepui.png', @alergeni = @alergeni, @idPreparat = @id OUTPUT;

DELETE FROM @alergeni;
EXEC AddPreparat @denumire = N'Cartofi prajiti', @pret = 12.00, @cantitatePortie = 200, @cantitateTotala = 8000,
    @descriere = N'Cartofi prajiti crocanti, sare de mare',
    @calorii = 350, @grasimi = 15.0, @carbohidrati = 48.0, @proteine = 5.0, @sare = 1.2,
    @idCategorie = 12, @caleFotografie = NULL, @alergeni = @alergeni, @idPreparat = @id OUTPUT;

DELETE FROM @alergeni;
INSERT INTO @alergeni SELECT IdAlergen FROM Alergen WHERE Denumire IN (N'Peste');
EXEC AddPreparat @denumire = N'Pastrav la gratar', @pret = 45.00, @cantitatePortie = 300, @cantitateTotala = 2000,
    @descriere = N'Pastrav proaspat la gratar, lamaie, ierburi aromatice',
    @calorii = 420, @grasimi = 22.0, @carbohidrati = 0.0, @proteine = 38.0, @sare = 1.6,
    @idCategorie = 10, @caleFotografie = NULL, @alergeni = @alergeni, @idPreparat = @id OUTPUT;

DELETE FROM @alergeni;
EXEC AddPreparat @denumire = N'Coca-Cola', @pret = 8.00, @cantitatePortie = 330, @cantitateTotala = 10000,
    @descriere = NULL, @calorii = NULL, @grasimi = NULL, @carbohidrati = NULL, @proteine = NULL, @sare = NULL,
    @idCategorie = 17, @caleFotografie = NULL, @alergeni = @alergeni, @idPreparat = @id OUTPUT;

DELETE FROM @alergeni;
INSERT INTO @alergeni SELECT IdAlergen FROM Alergen WHERE Denumire IN (N'Gluten', N'Oua', N'Lapte', N'Mustar', N'Peste');
EXEC AddPreparat @denumire = N'Hummus cu fasii de vita', @pret = 56.50, @cantitatePortie = 420, @cantitateTotala = 4200,
    @descriere = N'Hummus din năut și tahini, cu ulei de măsline, zeamă de lămâie și usturoi, completat cu fâșii fragede de vită, rodie, sumac și susan, servit cu lipie.',
    @calorii = 720, @grasimi = 42, @carbohidrati = NULL, @proteine = NULL, @sare = NULL,
    @idCategorie = 2, @caleFotografie = N'/Images/hummus.png', @alergeni = @alergeni, @idPreparat = @id OUTPUT;
GO

-- ===== UN MENIU EXEMPLU: "Meniu Pastrav" (pastrav 300g + cartofi 200g) =====
DECLARE @idMeniu INT;
DECLARE @componente dbo.MeniuPreparatType;
INSERT INTO @componente (IdPreparat, CantitatePortie)
SELECT IdPreparat, 300 FROM Preparat WHERE Denumire = N'Pastrav la gratar'
UNION ALL
SELECT IdPreparat, 200 FROM Preparat WHERE Denumire = N'Cartofi prajiti';

EXEC AddMeniu @denumire = N'Meniu Pastrav', @idCategorie = 10, @componente = @componente, @idMeniu = @idMeniu OUTPUT;
GO

-- ===== UTILIZATORI =====
INSERT INTO Utilizator (Nume, Prenume, Email, Telefon, ParolaHash, Rol) VALUES
    (N'Popescu',    N'Ion',    N'ion.popescu@test.ro',    N'0721234567',
     N'$2a$11$tmp5LGUz8bZix6k3aeXTW.zSoC261MmW4Kvgp1MFRKhs1l8xgb98K', N'Client'),
    (N'Ionescu',    N'Maria',  N'maria.ionescu@carol.ro', N'0731234567',
     N'$2a$11$sazzX0SCf7go2ocF5OaxM.99AYeVGt/i2z1F/H0I4yOC3YTbuatCq', N'Bucatar'),
    (N'Marinescu',  N'Andrei', N'manager@carol.ro',       N'0741234567',
     N'$2a$11$Dy8NZJgrzHHbC7y0osBmqeyttWC.cD9YLZUWuJzzrBpUz45RXGhuW', N'Manager'),
    (N'Vasilescu',  N'George', N'george@livrator.com',    N'0740111111',
     N'$2a$11$uNa0CRD1zF/Zi3PdBMOcK.WXieBdWtg247Ts.i2xdUYkdj4QuX8vO', N'Livrator'),
    (N'Popa',       N'Dan',    N'dan@livrator.com',       N'0740222222',
     N'$2a$11$uNa0CRD1zF/Zi3PdBMOcK.WXieBdWtg247Ts.i2xdUYkdj4QuX8vO', N'Livrator');
GO

-- ===== ADRESA + O COMANDA LIVRATA PENTRU CLIENTUL DE TEST =====
DECLARE @idClient INT = (SELECT IdUtilizator FROM Utilizator WHERE Email = N'ion.popescu@test.ro');
DECLARE @idAdresa INT, @idComanda INT;

EXEC AddAdresa @idUtilizator = @idClient, @adresa = N'Strada Mihai Eminescu 10, Braila',
    @esteImplicita = 1, @idAdresa = @idAdresa OUTPUT;

DECLARE @iteme dbo.ItemComandaType;
INSERT INTO @iteme (IdPreparat, IdMeniu, Cantitate)
SELECT IdPreparat, NULL, 2 FROM Preparat WHERE Denumire = N'Ciorba de pui a la grec'
UNION ALL
SELECT IdPreparat, NULL, 1 FROM Preparat WHERE Denumire = N'Cartofi prajiti';

-- 2 x 28.50 + 1 x 12.00 = 69.00 lei; sub 100 lei => transport 15 lei.
DECLARE @ora DATETIME = DATEADD(MINUTE, 60, GETDATE());
EXEC PlaseazaComanda @idUtilizator = @idClient, @idAdresaLivrare = @idAdresa, @codComanda = N'RC-TEST-0001',
    @oraEstimataLivrare = @ora, @costMancare = 69.00, @costTransport = 15.00, @discount = 0,
    @itemeComanda = @iteme, @idComanda = @idComanda OUTPUT;

EXEC UpdateStareComanda @idComanda = @idComanda, @nouaStare = N'livrata';
GO

-- ===== VERIFICARE =====
SELECT 'Categorii' AS Tabela, COUNT(*) AS NumarRanduri FROM Categorie
UNION ALL SELECT 'Alergeni', COUNT(*) FROM Alergen
UNION ALL SELECT 'Preparate', COUNT(*) FROM Preparat
UNION ALL SELECT 'PreparatAlergen', COUNT(*) FROM PreparatAlergen
UNION ALL SELECT 'Fotografii', COUNT(*) FROM Fotografie
UNION ALL SELECT 'Meniuri', COUNT(*) FROM Meniu
UNION ALL SELECT 'Utilizatori', COUNT(*) FROM Utilizator
UNION ALL SELECT 'Adrese', COUNT(*) FROM AdresaLivrare
UNION ALL SELECT 'Comenzi', COUNT(*) FROM Comanda;
GO
