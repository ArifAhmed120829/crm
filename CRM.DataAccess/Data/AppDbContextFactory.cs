using System;
using System.IO;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CRM.DataAccess.Data
{
    /// <summary>
    /// Design-time factory for AppDbContext so EF tools can create the context.
    /// </summary>
    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {
            string? connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");

            // Try appsettings.json in this project
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                var localSettings = Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json");
                if (File.Exists(localSettings))
                {
                    connectionString = ReadConnectionStringFromJson(localSettings);
                }
            }

            // Try CRM.Application appsettings.json one level up
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                var appSettingsPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "CRM.Application", "appsettings.json");
                if (File.Exists(appSettingsPath))
                {
                    connectionString = ReadConnectionStringFromJson(appSettingsPath);
                }
            }

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Could not find a database connection string for design-time DbContext creation. Set ConnectionStrings__DefaultConnection or add appsettings.json with DefaultConnection.");
            }

            var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            optionsBuilder.UseNpgsql(connectionString);

            return new AppDbContext(optionsBuilder.Options);
        }

        private static string? ReadConnectionStringFromJson(string path)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("ConnectionStrings", out var csElement) && csElement.ValueKind == JsonValueKind.Object)
                {
                    if (csElement.TryGetProperty("DefaultConnection", out var defaultConn) && defaultConn.ValueKind == JsonValueKind.String)
                    {
                        return defaultConn.GetString();
                    }
                }
            }
            catch
            {
                // ignore parse errors and return null
            }

            return null;
        }
    }
}
