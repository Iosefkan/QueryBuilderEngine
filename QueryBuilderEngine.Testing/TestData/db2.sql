-- IBM Db2 seed data

-- Customers table
CREATE TABLE customers (
id INTEGER NOT NULL GENERATED ALWAYS AS IDENTITY (START WITH 1, INCREMENT BY 1),
name VARCHAR(100) NOT NULL,
age INTEGER NOT NULL,
city VARCHAR(100) NOT NULL,
created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
PRIMARY KEY (id)
);

-- A small uniqueness constraint slightly different from other scripts
CREATE UNIQUE INDEX ux_customers_name_city ON customers (name, city);

-- Orders table
CREATE TABLE orders (
id INTEGER NOT NULL GENERATED ALWAYS AS IDENTITY (START WITH 1, INCREMENT BY 1),
customer_id INTEGER NOT NULL,
total DECIMAL(10,2) NOT NULL,
status VARCHAR(20) NOT NULL,
created_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
CONSTRAINT fk_orders_customer FOREIGN KEY (customer_id) REFERENCES customers (id) ON DELETE CASCADE
);

-- Seed customers
INSERT INTO customers (name, age, city) VALUES
('Anya', 32, 'Warsaw'),
('Bruno', 41, 'Milan'),
('Clara', 27, 'Vienna'),
('Diego', 29, 'Lisbon'),
('Elena', 35, 'Prague');

-- Seed orders with slightly different statuses and totals
INSERT INTO orders (customer_id, total, status) VALUES
(1, 199.90, 'completed'),
(1, 49.99, 'processing'),
(2, 500.00, 'completed'),
(3, 75.25, 'refunded'),
(5, 20.00, 'completed'),
(4, 310.10, 'shipped');


