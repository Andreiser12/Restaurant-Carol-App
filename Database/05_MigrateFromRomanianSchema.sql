-- =====================================================================
-- Script 05: Migrating an EXISTING database from the old Romanian schema
--
-- For a database created with the old scripts (tables Categorie, Preparat, Comanda, ...).
-- Run order: 01_CreateTables.sql -> this script -> 02_TableTypes.sql -> 03_StoredProcedures.sql
--
-- What it does, in a single transaction (if anything fails, nothing changes):
--   1. copies every row into the new English tables created by script 01, keeping the ids;
--   2. translates the stored values (roles, order statuses, category types) to English;
--   3. drops the old views, procedures, table types and tables;
--   4. translates the menu content (dish names and descriptions, categories, allergens, menus).
-- Back up the database before running it.
-- =====================================================================

USE RestaurantCarol;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID(N'dbo.Categorie', N'U') IS NULL
BEGIN
    PRINT N'The old Romanian tables do not exist: nothing to migrate.';
    SET NOEXEC ON;
END
GO

IF OBJECT_ID(N'dbo.Category', N'U') IS NULL OR EXISTS (SELECT 1 FROM dbo.Category)
BEGIN
    RAISERROR(N'Run 01_CreateTables.sql first: the new English tables must exist and be empty.', 16, 1);
    SET NOEXEC ON;
END
GO

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

-- ===== 1-2. Copy the data (same ids), translating the stored values =====
SET IDENTITY_INSERT dbo.Category ON;
INSERT INTO dbo.Category (CategoryId, Name, Type)
SELECT IdCategorie, Denumire, CASE WHEN Tip IN (N'Bauturi', N'Bautura') THEN N'Drinks' ELSE N'Food' END
FROM dbo.Categorie;
SET IDENTITY_INSERT dbo.Category OFF;

SET IDENTITY_INSERT dbo.Allergen ON;
INSERT INTO dbo.Allergen (AllergenId, Name) SELECT IdAlergen, Denumire FROM dbo.Alergen;
SET IDENTITY_INSERT dbo.Allergen OFF;

SET IDENTITY_INSERT dbo.AppUser ON;
INSERT INTO dbo.AppUser (UserId, LastName, FirstName, Email, Phone, PasswordHash, Role)
SELECT IdUtilizator, Nume, Prenume, Email, Telefon, ParolaHash,
       CASE Rol WHEN N'Bucatar' THEN N'Chef' WHEN N'Livrator' THEN N'DeliveryDriver'
                WHEN N'Manager' THEN N'Manager' ELSE N'Customer' END
FROM dbo.Utilizator;
SET IDENTITY_INSERT dbo.AppUser OFF;

SET IDENTITY_INSERT dbo.DeliveryAddress ON;
INSERT INTO dbo.DeliveryAddress (AddressId, UserId, Address, IsDefault)
SELECT IdAdresa, IdUtilizator, Adresa, EsteImplicita FROM dbo.AdresaLivrare;
SET IDENTITY_INSERT dbo.DeliveryAddress OFF;

SET IDENTITY_INSERT dbo.Dish ON;
INSERT INTO dbo.Dish (DishId, Name, Price, PortionSize, StockQuantity, Description,
                      Calories, Fat, Carbohydrates, Protein, Salt, CategoryId)
SELECT IdPreparat, Denumire, Pret, CantitatePortie, CantitateTotala, Descriere,
       Calorii, Grasimi, Carbohidrati, Proteine, Sare, IdCategorie
FROM dbo.Preparat;
SET IDENTITY_INSERT dbo.Dish OFF;

SET IDENTITY_INSERT dbo.Menu ON;
INSERT INTO dbo.Menu (MenuId, Name, CategoryId) SELECT IdMeniu, Denumire, IdCategorie FROM dbo.Meniu;
SET IDENTITY_INSERT dbo.Menu OFF;

SET IDENTITY_INSERT dbo.Photo ON;
INSERT INTO dbo.Photo (PhotoId, DishId, FilePath) SELECT IdFotografie, IdPreparat, CaleFisier FROM dbo.Fotografie;
SET IDENTITY_INSERT dbo.Photo OFF;

INSERT INTO dbo.DishAllergen (DishId, AllergenId) SELECT IdPreparat, IdAlergen FROM dbo.PreparatAlergen;
INSERT INTO dbo.MenuDish (MenuId, DishId, PortionSize) SELECT IdMeniu, IdPreparat, CantitatePortie FROM dbo.MeniuPreparat;

-- IdPlataStripe exists only if the old script 06_PlataOnline.sql was run.
IF COL_LENGTH(N'dbo.Comanda', N'IdPlataStripe') IS NULL
    EXEC(N'ALTER TABLE dbo.Comanda ADD IdPlataStripe NVARCHAR(255) NULL;');

SET IDENTITY_INSERT dbo.CustomerOrder ON;
EXEC(N'
INSERT INTO dbo.CustomerOrder (OrderId, OrderCode, UserId, DeliveryAddressId, OrderDate, EstimatedDelivery,
                               Status, FoodCost, DeliveryCost, Discount, StripePaymentId)
SELECT IdComanda, CodComanda, IdUtilizator, IdAdresaLivrare, DataComanda, OraEstimataLivrare,
       CASE Stare WHEN N''inregistrata'' THEN N''Registered'' WHEN N''se pregateste'' THEN N''Preparing''
                  WHEN N''a plecat la client'' THEN N''OutForDelivery'' WHEN N''livrata'' THEN N''Delivered''
                  ELSE N''Cancelled'' END,
       CostMancare, CostTransport, Discount, IdPlataStripe
FROM dbo.Comanda;');
SET IDENTITY_INSERT dbo.CustomerOrder OFF;

SET IDENTITY_INSERT dbo.OrderItem ON;
INSERT INTO dbo.OrderItem (OrderItemId, OrderId, DishId, MenuId, Quantity)
SELECT IdItemComanda, IdComanda, IdPreparat, IdMeniu, Cantitate FROM dbo.ItemComanda;
SET IDENTITY_INSERT dbo.OrderItem OFF;

-- ===== 3. Drop the old objects =====
-- All views and procedures are dropped (script 03 recreates the ones the application uses),
-- except the SSMS database diagram procedures.
DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql += N'DROP ' + CASE o.type WHEN 'V' THEN N'VIEW ' ELSE N'PROCEDURE ' END
             + QUOTENAME(SCHEMA_NAME(o.schema_id)) + N'.' + QUOTENAME(o.name) + N';' + CHAR(10)
FROM sys.objects o
WHERE o.type IN ('V', 'P') AND o.is_ms_shipped = 0 AND o.name NOT LIKE N'sp[_]%diagram%';
EXEC sys.sp_executesql @sql;

DROP TABLE dbo.ItemComanda, dbo.MeniuPreparat, dbo.PreparatAlergen, dbo.Fotografie, dbo.Comanda;
DROP TABLE dbo.Meniu, dbo.Preparat, dbo.AdresaLivrare, dbo.Utilizator, dbo.Alergen, dbo.Categorie;

IF TYPE_ID(N'dbo.IdAlergenType') IS NOT NULL DROP TYPE dbo.IdAlergenType;
IF TYPE_ID(N'dbo.ItemComandaType') IS NOT NULL DROP TYPE dbo.ItemComandaType;
IF TYPE_ID(N'dbo.MeniuPreparatType') IS NOT NULL DROP TYPE dbo.MeniuPreparatType;

-- ===== 4. Translate the menu content to English =====
UPDATE dbo.Category SET Name = N'Breakfast' WHERE Name = N'Mic Dejun';
UPDATE dbo.Category SET Name = N'Starters' WHERE Name = N'Starter';
UPDATE dbo.Category SET Name = N'Salads' WHERE Name = N'Salate';
UPDATE dbo.Category SET Name = N'Soups' WHERE Name = N'Ciorbe';
UPDATE dbo.Category SET Name = N'Poultry Dishes' WHERE Name = N'Preparate din carne de pasare';
UPDATE dbo.Category SET Name = N'Pork Dishes' WHERE Name = N'Preparate din carne de porc';
UPDATE dbo.Category SET Name = N'Turkish Menu' WHERE Name = N'Meniu Turcesc';
UPDATE dbo.Category SET Name = N'Traditional Dishes' WHERE Name = N'Produse Traditionale';
UPDATE dbo.Category SET Name = N'Fish & Seafood' WHERE Name = N'Peste si Fructe de Mare';
UPDATE dbo.Category SET Name = N'Side Dishes' WHERE Name = N'Garnituri';
UPDATE dbo.Category SET Name = N'Side Salads' WHERE Name = N'Salate de insotire';
UPDATE dbo.Category SET Name = N'Desserts' WHERE Name = N'Desert';
UPDATE dbo.Category SET Name = N'Extras' WHERE Name = N'Extra';
UPDATE dbo.Category SET Name = N'Drinks' WHERE Name = N'Bauturi';
UPDATE dbo.Category SET Name = N'Soft Drinks' WHERE Name = N'Sucuri Acidulate';

UPDATE dbo.Allergen SET Name = N'Eggs' WHERE Name = N'Oua';
UPDATE dbo.Allergen SET Name = N'Milk' WHERE Name = N'Lapte';
UPDATE dbo.Allergen SET Name = N'Celery' WHERE Name = N'Telina';
UPDATE dbo.Allergen SET Name = N'Mustard' WHERE Name = N'Mustar';
UPDATE dbo.Allergen SET Name = N'Sesame' WHERE Name = N'Susan';
UPDATE dbo.Allergen SET Name = N'Soy' WHERE Name = N'Soia';
UPDATE dbo.Allergen SET Name = N'Fish' WHERE Name = N'Peste';
UPDATE dbo.Allergen SET Name = N'Crustaceans' WHERE Name = N'Crustacee';
UPDATE dbo.Allergen SET Name = N'Molluscs' WHERE Name = N'Moluste';
UPDATE dbo.Allergen SET Name = N'Peanuts' WHERE Name = N'Arahide';
UPDATE dbo.Allergen SET Name = N'Tree Nuts' WHERE Name = N'Fructe cu coaja lemnoasa';
UPDATE dbo.Allergen SET Name = N'Sulphites' WHERE Name = N'Sulfati';
UPDATE dbo.Allergen SET Name = N'Walnuts' WHERE Name = N'Nuci';

UPDATE dbo.Menu SET Name = N'Trout Menu' WHERE Name = N'Meniu Pastrav';
UPDATE dbo.Menu SET Name = N'Triple Turkish' WHERE Name = N'Triple Turkyie';

UPDATE dbo.Dish SET Name = N'French Baguette', Description = N'Baguette, avocado, cherry tomatoes, red onion, cream cheese, smoked salmon, eggs' WHERE Name = N'French Baghuette';
UPDATE dbo.Dish SET Name = N'Hummus with Beef Strips', Description = N'Chickpea and tahini hummus with olive oil, lemon juice and garlic, topped with tender beef strips, pomegranate, sumac and sesame, served with flatbread.' WHERE Name = N'Hummus cu fasii de vita';
UPDATE dbo.Dish SET Name = N'Pike Roe', Description = N'Pike roe with red onion and lemon juice, served with baguette.' WHERE Name = N'Icre de stiuca';
UPDATE dbo.Dish SET Name = N'Bruschetta with Gorgonzola and Hot Pepper', Description = N'Baguette, cream cheese, gorgonzola, hot pepper, arugula' WHERE Name = N'Bruscheta cu gorgonzola si ardei picant';
UPDATE dbo.Dish SET Name = N'Caesar Salad with Grilled Shrimp', Description = N'Caesar salad with grilled shrimp, pita croutons, crispy bacon, cherry tomatoes, parmesan and Caesar dressing.' WHERE Name = N'Salata caesar cu creveti la gratar';
UPDATE dbo.Dish SET Name = N'Chicken Caesar Salad', Description = N'Caesar salad with grilled chicken breast, pita croutons, crispy bacon, cherry tomatoes, parmesan and Caesar dressing.' WHERE Name = N'Salata Caesar cu pui';
UPDATE dbo.Dish SET Name = N'Greek Salad', Description = N'Fresh salad with seasonal greens, cherry tomatoes, cucumber, red onion, bell pepper, olives and feta cheese, seasoned with oregano and dressing, served with pita.' WHERE Name = N'Salata Greceasca';
UPDATE dbo.Dish SET Name = N'Greek-Style Chicken Soup', Description = N'Chicken soup with sour cream, egg, vegetables, jasmine rice and lemon' WHERE Name = N'Ciorba de pui a la grec';
UPDATE dbo.Dish SET Name = N'Tripe Soup', Description = N'Beef tripe soup with sour cream and garlic, served with hot pepper.' WHERE Name = N'Ciorba de burta';
UPDATE dbo.Dish SET Name = N'Lentil Soup', Description = N'Cream of lentil soup with vegetables, flavoured with mint, served with crispy croutons.' WHERE Name = N'Supa de linte';
UPDATE dbo.Dish SET Name = N'Carol Burger', Description = N'Juicy beef burger with onion jam, camembert cheese, barbecue sauce and a fluffy bun, served with fries, parmesan, garlic and parsley, with cocktail sauce.' WHERE Name = N'Burger Carol';
UPDATE dbo.Dish SET Name = N'Love Me Tender', Description = N'Tender chicken breast strips in a crispy cornflake crust, served with fries and cocktail sauce.' WHERE Name = N'Love me tender';
UPDATE dbo.Dish SET Name = N'Chicken Quesadilla', Description = N'Tortilla, chicken breast, bell pepper, avocado, mozzarella, cocktail sauce, fries' WHERE Name = N'Quesadilla cu pui';
UPDATE dbo.Dish SET Name = N'Duck Leg with Thyme Sauce', Description = N'Duck leg, potato wedges, thyme sauce' WHERE Name = N'Pulpa de Rata cu sos de cimbru';
UPDATE dbo.Dish SET Name = N'Chicken Breast with Gorgonzola Sauce', Description = N'Chicken breast with mashed potatoes, served with gorgonzola sauce, walnuts and broccoli' WHERE Name = N'Piept de pui cu sos de gorgonzola';
UPDATE dbo.Dish SET Name = N'Creamy Chicken', Description = N'Chicken breast, mushrooms, cooking cream, garlic, oregano, potato wedges' WHERE Name = N'Pui cremos';
UPDATE dbo.Dish SET Name = N'BBQ Pork Ribs', Description = N'Tender pork ribs, slow-cooked and glazed with barbecue sauce, served with homemade potato wedges' WHERE Name = N'Coaste de porc BBQ';
UPDATE dbo.Dish SET Name = N'Pork Chop in Mushroom Sauce', Description = N'Pork chop, potato wedges, cooking cream, asparagus, mushroom sauce' WHERE Name = N'Cotlet de porc in sos de ciuperci';
UPDATE dbo.Dish SET Name = N'Pork Neck Provencal', Description = N'Tender pork neck baked in a slightly spicy sauce with smoked cheese and crispy bacon, for an intense, savoury taste. Served with homemade potato wedges' WHERE Name = N'Ceafa provance';
UPDATE dbo.Dish SET Name = N'Turkish Beef Specialty', Description = N'Beef tenderloin, hot pepper, potatoes, mushrooms, yogurt, tomatoes, butter, parsley, sauce' WHERE Name = N'Specialitate turceasca de vita';
UPDATE dbo.Dish SET Name = N'Turkish Mixed Grill', Description = N'Mutton, lamb chop, chicken wings, chicken breast, bulgur, red onion, hot pepper, tomatoes, pita' WHERE Name = N'Mix Grill Turcesc';
UPDATE dbo.Dish SET Name = N'Adana Kebab', Description = N'Mutton kebab served with bulgur, onion, tomatoes, pepper paste, garlic, hot pepper and pita.' WHERE Name = N'Adana Kebab';
UPDATE dbo.Dish SET Name = N'Pan-Fried Lamb Pastrami', Description = N'Tender lamb pastrami cooked with garlic and aromatic herbs, served with fried polenta, cheese and roasted pepper.' WHERE Name = N'Pastrama de berbecut la tigaie';
UPDATE dbo.Dish SET Name = N'Mediterranean Seafood Pan', Description = N'Squid, shrimp, octopus, mussels, rice, vermicelli, butter, white wine, garlic, olives, basil, pepper, tomato sauce' WHERE Name = N'Tigaie Mediteraneana';
UPDATE dbo.Dish SET Name = N'Carol Perch Fillet', Description = N'Perch fillet, basmati rice, cherry tomato, garlic, lemon, chimichurri sauce' WHERE Name = N'File de biban Carol';
UPDATE dbo.Dish SET Name = N'Portuguese Shrimp', Description = N'Shrimp, garlic, white wine, butter, smoked paprika, baguette' WHERE Name = N'Creveti portughezi';
UPDATE dbo.Dish SET Name = N'Penne Quattro Formaggi', Description = N'Penne in a creamy sauce with gorgonzola, parmesan, mozzarella and cooking cream, served with crunchy walnuts.' WHERE Name = N'Penne quattro formaggi';
UPDATE dbo.Dish SET Name = N'Spaghetti Carbonara', Description = N'Spaghetti with crispy bacon, egg, parmesan and a creamy sauce, with a rich, intense taste.' WHERE Name = N'Spaghete carbonara';
UPDATE dbo.Dish SET Name = N'Penne Arrabbiata', Description = N'Penne, parmesan, olive oil, garlic, peeled tomatoes, basil, salt, cherry tomatoes, peperoncino' WHERE Name = N'Penne Arrabiata';
UPDATE dbo.Dish SET Name = N'Tiramisu', Description = N'Ladyfingers, espresso, mascarpone, cream, egg yolk' WHERE Name = N'Tiramisu';
UPDATE dbo.Dish SET Name = N'Sticky Toffee', Description = N'Dates, flour, egg, butter, caramel sauce, vegetable cream, vanilla ice cream' WHERE Name = N'Steaky Toffee';
UPDATE dbo.Dish SET Name = N'Snickers Cake', Description = N'White chocolate mousse, caramel, peanuts, milk chocolate' WHERE Name = N'Tort Snickers';
UPDATE dbo.Dish SET Name = N'Pizza Carol', Description = N'Dough, mozzarella, cheddar, bacon, jalapeno, arugula, basil, cherry tomatoes, barbecue sauce' WHERE Name = N'Pizza Carol';
UPDATE dbo.Dish SET Name = N'Pizza Philadelphia', Description = N'Mozzarella, parmesan, Philadelphia cheese, bell pepper, eggs, mushrooms, olives, Prague ham' WHERE Name = N'Pizza Philadelphia';
UPDATE dbo.Dish SET Name = N'Pizza Diavola', Description = N'Dough, tomato sauce, mozzarella, spicy salami, sausages, jalapeno, chili' WHERE Name = N'Pizza Diavola';
UPDATE dbo.Dish SET Name = N'Grilled Chicken Breast', Description = N'Marinated chicken breast with spices, served with a side dish of your choice' WHERE Name = N'Piept de pui la gratar';
UPDATE dbo.Dish SET Name = N'French Fries', Description = N'Crispy french fries, sea salt' WHERE Name = N'Cartofi prajiti';
UPDATE dbo.Dish SET Name = N'Grilled Trout', Description = N'Fresh grilled trout, lemon, aromatic herbs' WHERE Name = N'Pastrav la gratar';
UPDATE dbo.Dish SET Name = N'test', Description = N'test for adding a dish' WHERE Name = N'test';
UPDATE dbo.Dish SET Name = N'extra test' WHERE Name = N'teste extra';

-- The dish photos were renamed to English file names.
UPDATE dbo.Photo SET FilePath = N'/Images/adana-kebab.png' WHERE FilePath = N'/Images/adanakebab.png';
UPDATE dbo.Photo SET FilePath = N'/Images/penne-arrabbiata.png' WHERE FilePath = N'/Images/arrabiata.png';
UPDATE dbo.Photo SET FilePath = N'/Images/bruschetta-gorgonzola.png' WHERE FilePath = N'/Images/bruschetacugorgonzola.png';
UPDATE dbo.Photo SET FilePath = N'/Images/carol-burger.png' WHERE FilePath = N'/Images/burgercarol.png';
UPDATE dbo.Photo SET FilePath = N'/Images/pork-neck-provencal.png' WHERE FilePath = N'/Images/ceafaprovance.png';
UPDATE dbo.Photo SET FilePath = N'/Images/tripe-soup.png' WHERE FilePath = N'/Images/ciorbadeburta.png';
UPDATE dbo.Photo SET FilePath = N'/Images/chicken-soup.png' WHERE FilePath = N'/Images/ciorbadepui.png';
UPDATE dbo.Photo SET FilePath = N'/Images/bbq-pork-ribs.png' WHERE FilePath = N'/Images/coaste.png';
UPDATE dbo.Photo SET FilePath = N'/Images/pork-chop.png' WHERE FilePath = N'/Images/cotletdeporc.png';
UPDATE dbo.Photo SET FilePath = N'/Images/portuguese-shrimp.png' WHERE FilePath = N'/Images/creveti.png';
UPDATE dbo.Photo SET FilePath = N'/Images/pizza-diavola.png' WHERE FilePath = N'/Images/diavola.png';
UPDATE dbo.Photo SET FilePath = N'/Images/perch-fillet.png' WHERE FilePath = N'/Images/filedebiban.png';
UPDATE dbo.Photo SET FilePath = N'/Images/french-baguette.png' WHERE FilePath = N'/Images/frenchbaghuette.png';
UPDATE dbo.Photo SET FilePath = N'/Images/pike-roe.png' WHERE FilePath = N'/Images/icredestiuca.png';
UPDATE dbo.Photo SET FilePath = N'/Images/love-me-tender.png' WHERE FilePath = N'/Images/lovemetender.png';
UPDATE dbo.Photo SET FilePath = N'/Images/turkish-mixed-grill.png' WHERE FilePath = N'/Images/mixgrill.png';
UPDATE dbo.Photo SET FilePath = N'/Images/lamb-pastrami.png' WHERE FilePath = N'/Images/pastrama.png';
UPDATE dbo.Photo SET FilePath = N'/Images/chicken-breast.png' WHERE FilePath = N'/Images/pieptdepui.png';
UPDATE dbo.Photo SET FilePath = N'/Images/pizza-carol.png' WHERE FilePath = N'/Images/pizzacarol.png';
UPDATE dbo.Photo SET FilePath = N'/Images/creamy-chicken.png' WHERE FilePath = N'/Images/puicremos.png';
UPDATE dbo.Photo SET FilePath = N'/Images/duck-leg.png' WHERE FilePath = N'/Images/pulpaderata.png';
UPDATE dbo.Photo SET FilePath = N'/Images/chicken-quesadilla.png' WHERE FilePath = N'/Images/quesadila.png';
UPDATE dbo.Photo SET FilePath = N'/Images/caesar-salad.png' WHERE FilePath = N'/Images/salatacaesar.png';
UPDATE dbo.Photo SET FilePath = N'/Images/greek-salad.png' WHERE FilePath = N'/Images/salatagreceasca.png';
UPDATE dbo.Photo SET FilePath = N'/Images/chicken-caesar-salad.png' WHERE FilePath = N'/Images/salatapui.png';
UPDATE dbo.Photo SET FilePath = N'/Images/spaghetti-carbonara.png' WHERE FilePath = N'/Images/spaghete.png';
UPDATE dbo.Photo SET FilePath = N'/Images/turkish-beef-specialty.png' WHERE FilePath = N'/Images/specialitateturceasca.png';
UPDATE dbo.Photo SET FilePath = N'/Images/sticky-toffee.png' WHERE FilePath = N'/Images/steaky.png';
UPDATE dbo.Photo SET FilePath = N'/Images/lentil-soup.png' WHERE FilePath = N'/Images/supadelinte.png';
UPDATE dbo.Photo SET FilePath = N'/Images/seafood-pan.png' WHERE FilePath = N'/Images/tigaie.png';
UPDATE dbo.Photo SET FilePath = N'/Images/snickers-cake.png' WHERE FilePath = N'/Images/tort.png';

COMMIT TRANSACTION;
GO

SET NOEXEC OFF;
GO
