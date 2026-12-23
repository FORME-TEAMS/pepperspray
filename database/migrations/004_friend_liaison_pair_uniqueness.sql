-- Friend links are undirected. Keep the oldest row for each unordered pair,
-- then normalize its orientation before enforcing uniqueness.
DELETE duplicate
FROM `FriendLiaison` AS duplicate
INNER JOIN `FriendLiaison` AS keeper
  ON LEAST(keeper.`InitiatorId`, keeper.`ReceiverId`) = LEAST(duplicate.`InitiatorId`, duplicate.`ReceiverId`)
 AND GREATEST(keeper.`InitiatorId`, keeper.`ReceiverId`) = GREATEST(duplicate.`InitiatorId`, duplicate.`ReceiverId`)
 AND keeper.`Id` < duplicate.`Id`;

UPDATE `FriendLiaison`
SET `InitiatorId` = LEAST(`InitiatorId`, `ReceiverId`),
    `ReceiverId` = GREATEST(`InitiatorId`, `ReceiverId`);

ALTER TABLE `FriendLiaison`
  ADD UNIQUE KEY `UX_FriendLiaison_CharacterPair` (`InitiatorId`, `ReceiverId`);
