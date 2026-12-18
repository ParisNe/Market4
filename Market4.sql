-- Практическая работа 4. Выполните весь файл в SSMS на сервере NOBIK.
USE master;
GO
IF DB_ID(N'Market4') IS NULL EXEC(N'CREATE DATABASE [Market4]');
GO
USE [Market4];
GO
IF DB_NAME() <> N'Market4' THROW 50000, N'Не удалось открыть базу Market4.', 1;
SET XACT_ABORT ON;
BEGIN TRY
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.Roles',N'U') IS NULL
CREATE TABLE dbo.Roles(
 id int PRIMARY KEY, name nvarchar(30) NOT NULL UNIQUE);
IF OBJECT_ID(N'dbo.Users',N'U') IS NULL
CREATE TABLE dbo.Users(
 id int IDENTITY PRIMARY KEY,
 login nvarchar(40) NOT NULL UNIQUE,
 hash nvarchar(512) NOT NULL,
 roleId int NOT NULL REFERENCES dbo.Roles(id));
IF OBJECT_ID(N'dbo.Categories',N'U') IS NULL
CREATE TABLE dbo.Categories(
 id int IDENTITY PRIMARY KEY, name nvarchar(200) NOT NULL UNIQUE);
-- Цена одной упаковки в копейках
IF OBJECT_ID(N'dbo.Products',N'U') IS NULL
CREATE TABLE dbo.Products(
 id int IDENTITY PRIMARY KEY,
 title nvarchar(100) NOT NULL,
 description nvarchar(max) NOT NULL,
 price bigint NOT NULL CHECK(price>0),
 categoryId int NOT NULL REFERENCES dbo.Categories(id),
 photo nvarchar(255) NOT NULL,
 stock int NOT NULL CHECK(stock>=0),
 pack int NOT NULL CHECK(pack>0),
 active tinyint NOT NULL DEFAULT 1 CHECK(active IN(0,1)));
IF OBJECT_ID(N'dbo.Carts',N'U') IS NULL
CREATE TABLE dbo.Carts(
 id int IDENTITY PRIMARY KEY, userId int NOT NULL UNIQUE REFERENCES dbo.Users(id));
IF OBJECT_ID(N'dbo.CartItems',N'U') IS NULL
CREATE TABLE dbo.CartItems(
 cartId int NOT NULL REFERENCES dbo.Carts(id),
 productId int NOT NULL REFERENCES dbo.Products(id),
 qty int NOT NULL CHECK(qty>0),
 PRIMARY KEY(cartId,productId));
IF OBJECT_ID(N'dbo.Favorites',N'U') IS NULL
CREATE TABLE dbo.Favorites(
 userId int NOT NULL REFERENCES dbo.Users(id),
 productId int NOT NULL REFERENCES dbo.Products(id),
 PRIMARY KEY(userId,productId));
IF OBJECT_ID(N'dbo.PickupPoints',N'U') IS NULL
CREATE TABLE dbo.PickupPoints(
 id int IDENTITY PRIMARY KEY,
 name nvarchar(200) NOT NULL UNIQUE,
 active tinyint NOT NULL DEFAULT 1 CHECK(active IN(0,1)));
IF OBJECT_ID(N'dbo.Orders',N'U') IS NULL
CREATE TABLE dbo.Orders(
 id int IDENTITY PRIMARY KEY,
 userId int NOT NULL REFERENCES dbo.Users(id),
 created datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
 total bigint NOT NULL CHECK(total>0),
 method nvarchar(20) NOT NULL,
 address nvarchar(300) NULL,
 pointId int NULL REFERENCES dbo.PickupPoints(id),
 status nvarchar(40) NOT NULL DEFAULT N'Оформлен',
 CONSTRAINT CK_Orders_Receiving CHECK(
 (method=N'Доставка' AND total>=60000 AND LEN(LTRIM(RTRIM(ISNULL(address,N''))))>0 AND pointId IS NULL)
 OR (method=N'Самовывоз' AND pointId IS NOT NULL AND address IS NULL)));
IF OBJECT_ID(N'dbo.OrderItems',N'U') IS NULL
CREATE TABLE dbo.OrderItems(
 orderId int NOT NULL REFERENCES dbo.Orders(id),
 productId int NOT NULL REFERENCES dbo.Products(id),
 qty int NOT NULL CHECK(qty>0),
 unitPrice bigint NOT NULL CHECK(unitPrice>0),
 PRIMARY KEY(orderId,productId));
IF OBJECT_ID(N'dbo.Reviews',N'U') IS NULL
CREATE TABLE dbo.Reviews(
 id int IDENTITY PRIMARY KEY,
 userId int NOT NULL REFERENCES dbo.Users(id),
 productId int NOT NULL REFERENCES dbo.Products(id),
 rating int NOT NULL CHECK(rating BETWEEN 1 AND 5),
 body nvarchar(1500) NOT NULL,
 created datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME());

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Orders') AND name='ix_orders')
 CREATE INDEX ix_orders ON dbo.Orders(userId,created);
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.Reviews') AND name='ix_reviews')
 CREATE INDEX ix_reviews ON dbo.Reviews(productId);

IF NOT EXISTS(SELECT 1 FROM dbo.Roles WHERE id=1) INSERT dbo.Roles VALUES(1,N'User');
IF NOT EXISTS(SELECT 1 FROM dbo.Roles WHERE id=2) INSERT dbo.Roles VALUES(2,N'Admin');
IF NOT EXISTS(SELECT 1 FROM dbo.PickupPoints)
 INSERT dbo.PickupPoints(name) VALUES(N'Москва, ул. Лесная, 8'),(N'Москва, ул. Садовая, 12');
IF NOT EXISTS(SELECT 1 FROM dbo.Products)
BEGIN
 IF NOT EXISTS(SELECT 1 FROM dbo.Categories WHERE name=N'Открытки') INSERT dbo.Categories(name) VALUES(N'Открытки');
 IF NOT EXISTS(SELECT 1 FROM dbo.Categories WHERE name=N'Постеры') INSERT dbo.Categories(name) VALUES(N'Постеры');
 DECLARE @cards int=(SELECT id FROM dbo.Categories WHERE name=N'Открытки');
 DECLARE @posters int=(SELECT id FROM dbo.Categories WHERE name=N'Постеры');
 INSERT dbo.Products(title,description,price,categoryId,photo,stock,pack,active) VALUES
 (N'Цветение',N'Набор матовых открыток 10 × 15 см',59900,@cards,N'flower.jpg',12,6,1),
 (N'Летний дворец',N'Фотопостер формата А3',60000,@posters,N'china.jpg',8,1,1),
 (N'Путешествие',N'Открытка для почтового отправления',15000,@cards,N'china.jpg',3,1,1),
 (N'Ботаника',N'Интерьерный постер А4',39000,@posters,N'flower.jpg',0,1,1);
END;
COMMIT TRANSACTION;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
SELECT @@SERVERNAME AS ServerName, DB_NAME() AS DatabaseName,
 (SELECT COUNT(*) FROM sys.tables WHERE schema_id=SCHEMA_ID('dbo') AND is_ms_shipped=0) AS TableCount;
SELECT id,title,price/100.0 AS PriceRub,stock FROM dbo.Products ORDER BY id;
GO
