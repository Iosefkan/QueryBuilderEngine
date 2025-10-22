-- MySQL seed data

USE `database`;

CREATE TABLE IF NOT EXISTS `customers` (
  `id` INT NOT NULL AUTO_INCREMENT,
  `name` VARCHAR(100) NOT NULL,
  `age` INT NOT NULL,
  `city` VARCHAR(100) NOT NULL,
  PRIMARY KEY (`id`)
) ENGINE=InnoDB;

INSERT INTO `customers` (`name`, `age`, `city`) VALUES
('Mila', 24, 'Berlin'),
('Noah', 31, 'Paris'),
('Olivia', 28, 'Rome'),
('Liam', 26, 'Madrid'),
('Emma', 33, 'Lisbon');
