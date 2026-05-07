-- Migration: Add Shared With Me Feature (PostgreSQL)
-- Date: 2026-04-23
-- Description: Adds NoExpiry and IsViewed tracking to FileShares table

-- Add new columns to FileShares table (if they don't exist)
DO $$ 
BEGIN
    -- Add NoExpiry column
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'FileShares' AND column_name = 'NoExpiry'
    ) THEN
        ALTER TABLE "FileShares" ADD COLUMN "NoExpiry" BOOLEAN NOT NULL DEFAULT false;
    END IF;

    -- Add IsViewed column
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'FileShares' AND column_name = 'IsViewed'
    ) THEN
        ALTER TABLE "FileShares" ADD COLUMN "IsViewed" BOOLEAN NOT NULL DEFAULT false;
    END IF;

    -- Add ViewedAt column
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'FileShares' AND column_name = 'ViewedAt'
    ) THEN
        ALTER TABLE "FileShares" ADD COLUMN "ViewedAt" TIMESTAMP NULL;
    END IF;

    -- Add ExpiresAt column
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'FileShares' AND column_name = 'ExpiresAt'
    ) THEN
        ALTER TABLE "FileShares" ADD COLUMN "ExpiresAt" TIMESTAMP NULL;
    END IF;
END $$;

-- Add index for performance on unviewed count queries
CREATE INDEX IF NOT EXISTS "IX_FileShares_SharedToUserId_IsViewed" 
ON "FileShares"("SharedToUserId", "IsViewed") 
WHERE "IsViewed" = false;

-- Add index for expiry filtering
CREATE INDEX IF NOT EXISTS "IX_FileShares_NoExpiry_ExpiresAt" 
ON "FileShares"("NoExpiry", "ExpiresAt");

-- Add NoExpiry column to ExternalShares table
DO $$ 
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns 
        WHERE table_name = 'ExternalShares' AND column_name = 'NoExpiry'
    ) THEN
        ALTER TABLE "ExternalShares" ADD COLUMN "NoExpiry" BOOLEAN NOT NULL DEFAULT false;
    END IF;
END $$;

-- Display success message
DO $$ 
BEGIN
    RAISE NOTICE 'Migration completed successfully!';
END $$;
