using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Verification
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("Starting Verification...");

            // --- Test 1: CSV Parsing ---
            Console.WriteLine("\n--- Test 1: CSV Parsing ---");
            string headerLine = "Campaign Name,Platform,Date,Clicks,Impressions";
            string rowLine = "Summer Sale,Facebook,2023-01-01,120,5000";
            
            var headers = ParseCsvLine(headerLine);
            var values = ParseCsvLine(rowLine);

            if (headers.Count == 5 && values.Count == 5 && values[0] == "Summer Sale")
                Console.WriteLine("CSV Parse: PASSED");
            else
                Console.WriteLine($"CSV Parse: FAILED of {headers.Count} {values.Count}");


            // --- Test 2: Data Merging (Simulating GetDetailedList) ---
            Console.WriteLine("\n--- Test 2: Data Merging ---");
            
            // Mock Campaign Data
            var campaign = new 
            {
                Id = Guid.NewGuid(),
                CampaignName = "Test Campaign",
                ExtraData = "{\"Clicks\":\"120\",\"Impressions\":\"5000\"}"
            };

            var row = new Dictionary<string, object>
            {
                { "Id", campaign.Id },
                { "CampaignName", campaign.CampaignName }
            };

            // Merge Logic (copied from Controller)
            if (!string.IsNullOrEmpty(campaign.ExtraData))
            {
                try
                {
                    var extra = JsonSerializer.Deserialize<Dictionary<string, object>>(campaign.ExtraData);
                    if (extra != null)
                    {
                        foreach (var kvp in extra)
                        {
                            if (!row.ContainsKey(kvp.Key))
                            {
                                row[kvp.Key] = kvp.Value;
                            }
                        }
                    }
                }
                catch (Exception ex) { Console.WriteLine("Merge Error: " + ex.Message); }
            }

            // Verify Merge
            if (row.ContainsKey("Clicks") && row["Clicks"].ToString() == "120")
            {
                Console.WriteLine("Data Merge: PASSED");
                Console.WriteLine($"Merged Keys: {string.Join(", ", row.Keys)}");
            }
            else
            {
                Console.WriteLine("Data Merge: FAILED");
            }
        }

        static List<string> ParseCsvLine(string line)
        {
            // Simple logic for test
            return line.Split(',').ToList();
        }
    }
}
