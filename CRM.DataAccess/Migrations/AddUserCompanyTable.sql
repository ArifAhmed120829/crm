-- Migration: Add UserCompanies table for multi-company support
-- Date: 2024-03-16

-- Create UserCompanies table
CREATE TABLE IF NOT EXISTS "UserCompanies" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL,
    "CompanyId" UUID NOT NULL,
    "Role" INTEGER NOT NULL,
    "IsDefault" BOOLEAN NOT NULL DEFAULT FALSE,
    "DateAdded" TIMESTAMP NOT NULL DEFAULT NOW(),
    "DateUpdated" TIMESTAMP NULL,
    "IsActive" BOOLEAN NOT NULL DEFAULT TRUE,
    
    CONSTRAINT "FK_UserCompanies_Users_UserId" 
        FOREIGN KEY ("UserId") REFERENCES "Users"("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_UserCompanies_Companies_CompanyId" 
        FOREIGN KEY ("CompanyId") REFERENCES "Companies"("Id") ON DELETE CASCADE
);

-- Create unique index on UserId and CompanyId combination
CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserCompanies_UserId_CompanyId" 
    ON "UserCompanies" ("UserId", "CompanyId");

-- Create index on UserId for faster lookups
CREATE INDEX IF NOT EXISTS "IX_UserCompanies_UserId" 
    ON "UserCompanies" ("UserId");

-- Create index on CompanyId for faster lookups
CREATE INDEX IF NOT EXISTS "IX_UserCompanies_CompanyId" 
    ON "UserCompanies" ("CompanyId");

-- Migrate existing users to UserCompanies table
-- This creates a UserCompany entry for each existing user with their current company and role
INSERT INTO "UserCompanies" ("Id", "UserId", "CompanyId", "Role", "IsDefault", "DateAdded", "IsActive")
SELECT 
    gen_random_uuid(),
    "Id" as "UserId",
    "CompanyId",
    COALESCE("Role", 4) as "Role", -- Default to SDR (4) if null
    TRUE as "IsDefault",
    COALESCE("DateAdded", NOW()) as "DateAdded",
    "IsActive"
FROM "Users"
WHERE "IsDeleted" = FALSE
ON CONFLICT ("UserId", "CompanyId") DO NOTHING;

COMMENT ON TABLE "UserCompanies" IS 'Junction table for many-to-many relationship between Users and Companies';
COMMENT ON COLUMN "UserCompanies"."Role" IS 'User role in this specific company: 1=Admin, 2=CMO, 3=CSO, 4=SDR';
COMMENT ON COLUMN "UserCompanies"."IsDefault" IS 'Indicates if this is the users default company for login';
