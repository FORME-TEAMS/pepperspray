-- Pepperspray Remastered — initial MariaDB schema
-- Source: original SharedServices.Models and DatabaseConnection methods.
-- Target: MariaDB 10.11.x. Select the target schema in the client command.
-- The selected schema must match PEPPERSPRAY_DB_NAME used by the server.
--
-- Compatibility notes:
-- * uint fields map to INT UNSIGNED; int maps to INT; double maps to DOUBLE.
-- * DateTime fields are stored as BIGINT .NET ticks. The original SQLiteConnection
--   constructor defaults storeDateTimeAsTicks=true. Preserve this in the .NET adapter.
-- * String fields have no declared maximum in the original models; use LONGTEXT.
-- * Existing SQLite models declare indexes but no foreign keys or unique constraints.
--   Do not add FK/unique semantics until behavior has been audited.
-- * utf8mb4_bin keeps ordinary string equality case-sensitive like SQLite's default.
--   CharacterFindByNameIgnoreCase must use an explicit case-insensitive comparison.
-- * Original property spelling RecepientId is intentionally preserved.


CREATE TABLE IF NOT EXISTS `Character` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `UserId` INT UNSIGNED NOT NULL,
    `SpouseId` INT UNSIGNED NOT NULL,
    `AvatarSlot` LONGTEXT NULL,
    `NumberOfSlots` INT UNSIGNED NOT NULL,
    `LastLogin` BIGINT NOT NULL,
    `Name` LONGTEXT NULL,
    `Sex` LONGTEXT NULL,
    `Appearance` LONGTEXT NULL,
    `ProfileJSON` LONGTEXT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_Character_UserId` (`UserId`),
    KEY `IX_Character_SpouseId` (`SpouseId`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;

CREATE TABLE IF NOT EXISTS `User` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `AdminFlags` INT NOT NULL,
    `Currency` INT UNSIGNED NOT NULL,
    `Username` LONGTEXT NULL,
    `PasswordHash` LONGTEXT NULL,
    `Token` LONGTEXT NULL,
    `Status` LONGTEXT NULL,
    `LastSeenAt` BIGINT NOT NULL,
    `CreatedAt` BIGINT NOT NULL,
    `TotalSecondsOnline` DOUBLE NOT NULL,
    `LastEndpoints` LONGTEXT NULL,
    PRIMARY KEY (`Id`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;

CREATE TABLE IF NOT EXISTS `PhotoSlot` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `CharacterId` INT UNSIGNED NOT NULL,
    `Identifier` LONGTEXT NULL,
    `Hash` LONGTEXT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_PhotoSlot_CharacterId` (`CharacterId`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;

CREATE TABLE IF NOT EXISTS `FriendLiaison` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `InitiatorId` INT UNSIGNED NOT NULL,
    `ReceiverId` INT UNSIGNED NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_FriendLiaison_InitiatorId` (`InitiatorId`),
    KEY `IX_FriendLiaison_ReceiverId` (`ReceiverId`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;

CREATE TABLE IF NOT EXISTS `Gift` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `SenderId` INT UNSIGNED NOT NULL,
    `RecepientId` INT UNSIGNED NOT NULL,
    `Identifier` LONGTEXT NULL,
    `Message` LONGTEXT NULL,
    `Date` BIGINT NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_Gift_SenderId` (`SenderId`),
    KEY `IX_Gift_RecepientId` (`RecepientId`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;

CREATE TABLE IF NOT EXISTS `OfflineMessage` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `SenderId` INT UNSIGNED NOT NULL,
    `RecepientId` INT UNSIGNED NOT NULL,
    `Message` LONGTEXT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_OfflineMessage_SenderId` (`SenderId`),
    KEY `IX_OfflineMessage_RecepientId` (`RecepientId`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;

CREATE TABLE IF NOT EXISTS `BlacklistRecord` (
    `Id` INT UNSIGNED NOT NULL AUTO_INCREMENT,
    `UserId` INT UNSIGNED NOT NULL,
    `ViolatorId` INT UNSIGNED NOT NULL,
    PRIMARY KEY (`Id`),
    KEY `IX_BlacklistRecord_UserId` (`UserId`),
    KEY `IX_BlacklistRecord_ViolatorId` (`ViolatorId`)
) ENGINE=InnoDB DEFAULT CHARACTER SET=utf8mb4 COLLATE=utf8mb4_bin;
