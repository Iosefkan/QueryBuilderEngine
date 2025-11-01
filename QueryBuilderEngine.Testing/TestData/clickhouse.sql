-- Создание базы данных
CREATE DATABASE IF NOT EXISTS testdb;

-- Таблица ролей с древовидной структурой
DROP TABLE IF EXISTS testdb.roles;
CREATE TABLE IF NOT EXISTS testdb.roles
(
    id UInt64,
    role String,
    description String,
    parentId UInt64 DEFAULT 0
)
ENGINE = MergeTree
ORDER BY id;

-- Таблица пользователей
DROP TABLE IF EXISTS testdb.users;
CREATE TABLE IF NOT EXISTS testdb.users
(
    id UInt64,
    name String,
    email String,
    updatedAt DateTime DEFAULT now(),
    createdAt DateTime DEFAULT now(),
    roleId UInt64,
    isActive UInt8
)
ENGINE = MergeTree
ORDER BY id;

-- Вставка данных в таблицу roles
INSERT INTO testdb.roles (id, role, description, parentId) VALUES
(1, 'Admin', 'System administrator with full access', 0),
(2, 'Developer', 'Developer with access to codebase', 0),
(3, 'User', 'Regular end user', 0),
(4, 'Moderator', 'User content moderator', 0),
(5, 'Support', 'Customer support specialist', 0),
(6, 'Super Admin', 'Top-level admin privileges', 1),
(7, 'Content Admin', 'Manages content settings', 1),
(8, 'Frontend Developer', 'Works on UI/UX and frontend code', 2),
(9, 'Backend Developer', 'Works on server-side logic', 2),
(10, 'Beta User', 'User enrolled in beta testing', 3),
(11, 'Guest User', 'User with limited access', 3),
(12, 'Forum Moderator', 'Moderates forum content', 4),
(13, 'Chat Moderator', 'Moderates live chat content', 4),
(14, 'Tech Support', 'Technical support specialist', 5),
(15, 'Billing Support', 'Handles billing and accounts', 5);

-- Вставка данных в таблицу users
INSERT INTO testdb.users (id, name, email, updatedAt, createdAt, roleId, isActive) VALUES
(1, 'Alice', 'alice@example.com', now(), now(), 1, 1),
(2, 'Bob', 'bob@example.com', '2020-01-01 10:00:00', '2019-12-31 09:00:00', 2, 1),
(3, 'Charlie', 'charlie@example.com', '2023-05-12 12:21:52', '2022-11-15 14:12:00', 3, 1),
(4, 'Diana', 'diana@example.com', now(), now(), 2, 0),
(5, 'Eve', 'eve@example.com', '2021-07-01 08:30:00', '2021-07-01 08:00:00', 4, 1),
(6, 'Frank', 'frank@example.com', '2024-03-12 16:20:00', '2024-01-01 00:00:00', 5, 1),
(7, 'Grace', 'grace@example.com', now(), now(), 3, 0),
(8, 'Heidi', 'heidi@example.com', now(), now(), 4, 1),
(9, 'Ivan', 'ivan@example.com', '2020-09-01 15:00:00', '2020-08-15 11:00:00', 2, 1),
(10, 'Judy', 'judy@example.com', now(), now(), 5, 1),
(11, 'Zoe', 'zoe@example.com', now(), now(), 6, 1),
(12, 'Mike', 'mike@example.com', now(), now(), 9, 1),
(13, 'Nina', 'nina@example.com', now(), now(), 15, 1);
