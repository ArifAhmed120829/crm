-- Migration: Add Price column to Products table
-- Date: 2024-01-XX
-- Description: Adds a nullable Price column to store the general price for each product
-- Database: PostgreSQL

-- Add Price column to Products table if it doesn't exist
DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 
        FROM information_schema.columns 
        WHERE table_name = 'Products' 
        AND column_name = 'Price'
    ) THEN
        ALTER TABLE "Products"
        ADD COLUMN "Price" NUMERIC(18, 2) NULL;
        
        RAISE NOTICE 'Price column added to Products table successfully.';
    ELSE
        RAISE NOTICE 'Price column already exists in Products table.';
    END IF;
END $$;
