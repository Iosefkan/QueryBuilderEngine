-- PostgreSQL seed data

CREATE TABLE IF NOT EXISTS public.customers (
    id SERIAL PRIMARY KEY,
    name TEXT NOT NULL,
    age INT NOT NULL,
    city TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS public.orders (
    id SERIAL PRIMARY KEY,
    customer_id INT NOT NULL REFERENCES public.customers(id),
    total NUMERIC(10,2) NOT NULL,
    status TEXT NOT NULL
);

INSERT INTO public.customers (name, age, city) VALUES
('Alice', 30, 'New York'),
('Bob', 22, 'Los Angeles'),
('Carol', 27, 'San Francisco'),
('Dave', 35, 'New York'),
('Eve', 29, 'Chicago');

INSERT INTO public.orders (customer_id, total, status) VALUES
(1, 120.50, 'completed'),
(1, 75.00, 'completed'),
(3, 200.00, 'pending'),
(5, 15.25, 'completed'),
(2, 50.00, 'completed');
