-- Durable idempotency records for administrative currency adjustments.
-- Apply after 001_initial_schema.sql to the same schema selected for the server.
-- Keep records for at least as long as clients may retry an administrative request;
-- no automatic expiry is configured. Select the schema in the mysql client command.

CREATE TABLE IF NOT EXISTS `ManagementIdempotency` (
    `RequestKeyHash` CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    `PayloadHash` CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    `OperationType` VARCHAR(32) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    `AccountId` INT UNSIGNED NOT NULL,
    `Delta` BIGINT NOT NULL,
    `ResultCurrency` INT UNSIGNED NULL,
    `ResultState` VARCHAR(24) CHARACTER SET ascii COLLATE ascii_bin NULL,
    `CreatedAtUtc` DATETIME(6) NOT NULL,
    PRIMARY KEY (`RequestKeyHash`),
    KEY `IX_ManagementIdempotency_AccountCreated` (`AccountId`, `CreatedAtUtc`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;
