-- Migration: Add Shared With Me Feature
-- Date: 2026-04-23
-- Description: Adds NoExpiry and IsViewed tracking to FileShares table

-- Add new columns to FileShares table
ALTER TABLE FileShares 
ADD NoExpiry BIT NOT NULL DEFAULT 0;

ALTER TABLE FileShares 
ADD IsViewed BIT NOT NULL DEFAULT 0;

ALTER TABLE FileShares 
ADD ViewedAt DATETIME NULL;

-- Add index for performance on unviewed count queries
CREATE INDEX IX_FileShares_SharedToUserId_IsViewed 
ON FileShares(SharedToUserId, IsViewed) 
WHERE IsViewed = 0;

-- Add index for expiry filtering
CREATE INDEX IX_FileShares_NoExpiry_ExpiresAt 
ON FileShares(NoExpiry, ExpiresAt);

-- Add ExpiresAt column if it doesn't exist (for internal shares)
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'FileShares') AND name = 'ExpiresAt')
BEGIN
    ALTER TABLE FileShares ADD ExpiresAt DATETIME NULL;
END

-- Add NoExpiry column to ExternalShares table as well
IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'ExternalShares') AND name = 'NoExpiry')
BEGIN
    ALTER TABLE ExternalShares ADD NoExpiry BIT NOT NULL DEFAULT 0;
END

GO
