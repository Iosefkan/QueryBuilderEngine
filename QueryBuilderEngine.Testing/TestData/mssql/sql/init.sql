-- SQL Server initialization script

-- Create database if it doesn't exist
IF DB_ID(N'database') IS NULL
BEGIN
    CREATE DATABASE [database];
END
GO

USE [database];
GO

-- Create customers table if it doesn't exist
IF OBJECT_ID(N'dbo.customers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.customers
    (
        id   INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        name NVARCHAR(100)     NOT NULL,
        age  INT               NOT NULL,
        city NVARCHAR(100)     NOT NULL
    );
END
GO

-- Create orders table if it doesn't exist
IF OBJECT_ID(N'dbo.orders', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.orders
    (
        id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        customer_id INT               NOT NULL,
        total       DECIMAL(10,2)     NOT NULL,
        status      NVARCHAR(50)      NOT NULL,
        CONSTRAINT FK_orders_customers_customer_id FOREIGN KEY (customer_id)
            REFERENCES dbo.customers(id)
    );
END
GO

-- Seed customers with deterministic IDs to align with other providers
IF NOT EXISTS (SELECT 1 FROM dbo.customers)
BEGIN
    SET IDENTITY_INSERT dbo.customers ON;
    INSERT INTO dbo.customers (id, name, age, city) VALUES
        (1, N'Alice', 30, N'New York'),
        (2, N'Bob', 22, N'Los Angeles'),
        (3, N'Carol', 27, N'San Francisco'),
        (4, N'Dave', 35, N'New York'),
        (5, N'Eve', 29, N'Chicago');
    SET IDENTITY_INSERT dbo.customers OFF;
END
GO

-- Seed orders with deterministic IDs to align with other providers
IF NOT EXISTS (SELECT 1 FROM dbo.orders)
BEGIN
    SET IDENTITY_INSERT dbo.orders ON;
    INSERT INTO dbo.orders (id, customer_id, total, status) VALUES
        (1, 1, 120.50, N'completed'),
        (2, 1,  75.00, N'completed'),
        (3, 3, 200.00, N'pending'),
        (4, 5,  15.25, N'completed'),
        (5, 2,  50.00, N'completed');
    SET IDENTITY_INSERT dbo.orders OFF;
END
GO



