-- Enforce one ignore record per account/character pair.
-- Keep the oldest row for each pair before adding the unique key.
DELETE duplicate
FROM `BlacklistRecord` AS duplicate
INNER JOIN `BlacklistRecord` AS keeper
  ON keeper.`UserId` = duplicate.`UserId`
 AND keeper.`ViolatorId` = duplicate.`ViolatorId`
 AND keeper.`Id` < duplicate.`Id`;

ALTER TABLE `BlacklistRecord`
  ADD UNIQUE KEY `UX_BlacklistRecord_UserId_ViolatorId` (`UserId`, `ViolatorId`);
