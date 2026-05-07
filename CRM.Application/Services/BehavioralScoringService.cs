using CRM.Application.DTOs;
using CRM.Core.Models;
using CRM.DataAccess.Data;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace CRM.Application.Services
{
    public class BehavioralScoringService : IBehavioralScoringService
    {
        private readonly AppDbContext _context;
        
        // Signal type weights as per specification
        private readonly Dictionary<string, int> _signalWeights = new()
        {
            { "ProductPageVisit", 10 },
            { "PricingPageVisit", 5 },
            { "EmailReply", 7 },
            { "EmailEngagement", 5 },
            { "DemoAttended", 5 },
            { "IntentSignal", 5 }
        };

        public BehavioralScoringService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<LeadBehavioralSignal> TrackSignalAsync(TrackBehavioralSignalDto dto, Guid companyId)
        {
            var weight = GetSignalWeight(dto.SignalType);
            
            var signal = new LeadBehavioralSignal
            {
                LeadId = dto.LeadId,
                CompanyId = companyId,
                SignalType = dto.SignalType,
                SignalValue = weight,
                OccurredAt = dto.OccurredAt ?? DateTime.UtcNow,
                Source = dto.Source,
                Metadata = dto.Metadata != null ? JsonSerializer.Serialize(dto.Metadata) : null,
                IsActive = true,
                DateAdded = DateTime.UtcNow
            };

            _context.LeadBehavioralSignals.Add(signal);
            await _context.SaveChangesAsync();

            return signal;
        }

        public async Task<List<LeadBehavioralSignal>> TrackBulkSignalsAsync(BulkTrackBehavioralSignalDto dto, Guid companyId)
        {
            var signals = new List<LeadBehavioralSignal>();

            foreach (var signalDto in dto.Signals)
            {
                var weight = GetSignalWeight(signalDto.SignalType);
                
                var signal = new LeadBehavioralSignal
                {
                    LeadId = signalDto.LeadId,
                    CompanyId = companyId,
                    SignalType = signalDto.SignalType,
                    SignalValue = weight,
                    OccurredAt = signalDto.OccurredAt ?? DateTime.UtcNow,
                    Source = signalDto.Source,
                    Metadata = signalDto.Metadata != null ? JsonSerializer.Serialize(signalDto.Metadata) : null,
                    IsActive = true,
                    DateAdded = DateTime.UtcNow
                };

                signals.Add(signal);
            }

            _context.LeadBehavioralSignals.AddRange(signals);
            await _context.SaveChangesAsync();

            return signals;
        }

        public async Task<List<LeadBehavioralSignal>> GetLeadSignalsAsync(Guid leadId, string? signalType = null)
        {
            var query = _context.LeadBehavioralSignals
                .Where(s => s.LeadId == leadId && s.IsActive);

            if (!string.IsNullOrWhiteSpace(signalType))
            {
                query = query.Where(s => s.SignalType == signalType);
            }

            return await query
                .OrderByDescending(s => s.OccurredAt)
                .ToListAsync();
        }

        public async Task<int> CalculateRawBehavioralScoreAsync(Guid leadId)
        {
            var signals = await _context.LeadBehavioralSignals
                .Where(s => s.LeadId == leadId && s.IsActive)
                .ToListAsync();

            // Group by signal type and count occurrences
            var scoreByType = new Dictionary<string, int>();

            foreach (var signal in signals)
            {
                if (!scoreByType.ContainsKey(signal.SignalType))
                {
                    scoreByType[signal.SignalType] = 0;
                }

                // For most signals, we count them (multiple visits = multiple points)
                // For EmailEngagement, we check if there are 3+ opens in last 30 days
                if (signal.SignalType == "EmailEngagement")
                {
                    var recentOpens = signals
                        .Where(s => s.SignalType == "EmailEngagement" && 
                                   s.OccurredAt >= DateTime.UtcNow.AddDays(-30))
                        .Count();
                    
                    scoreByType[signal.SignalType] = recentOpens >= 3 ? 5 : 0;
                }
                else
                {
                    scoreByType[signal.SignalType] += signal.SignalValue;
                }
            }

            // Cap each signal type at its maximum value to prevent gaming
            var cappedScores = new Dictionary<string, int>
            {
                { "ProductPageVisit", Math.Min(scoreByType.GetValueOrDefault("ProductPageVisit", 0), 10) },
                { "PricingPageVisit", Math.Min(scoreByType.GetValueOrDefault("PricingPageVisit", 0), 5) },
                { "EmailReply", Math.Min(scoreByType.GetValueOrDefault("EmailReply", 0), 7) },
                { "EmailEngagement", scoreByType.GetValueOrDefault("EmailEngagement", 0) },
                { "DemoAttended", Math.Min(scoreByType.GetValueOrDefault("DemoAttended", 0), 5) },
                { "IntentSignal", Math.Min(scoreByType.GetValueOrDefault("IntentSignal", 0), 5) }
            };

            return cappedScores.Values.Sum();
        }

        public async Task<DateTime?> GetLastEngagementDateAsync(Guid leadId)
        {
            return await _context.LeadBehavioralSignals
                .Where(s => s.LeadId == leadId && s.IsActive)
                .OrderByDescending(s => s.OccurredAt)
                .Select(s => (DateTime?)s.OccurredAt)
                .FirstOrDefaultAsync();
        }

        public async Task<int> GetWeeksSinceLastEngagementAsync(Guid leadId)
        {
            var lastEngagement = await GetLastEngagementDateAsync(leadId);
            
            if (!lastEngagement.HasValue)
            {
                // If no engagement, calculate from lead creation date
                var lead = await _context.Leads.FindAsync(leadId);
                if (lead?.DateAdded != null)
                {
                    var daysSinceCreation = (DateTime.UtcNow - lead.DateAdded.Value).TotalDays;
                    return (int)Math.Floor(daysSinceCreation / 7);
                }
                return 0;
            }

            var daysSinceEngagement = (DateTime.UtcNow - lastEngagement.Value).TotalDays;
            return (int)Math.Floor(daysSinceEngagement / 7);
        }

        public int GetSignalWeight(string signalType)
        {
            return _signalWeights.GetValueOrDefault(signalType, 0);
        }
    }
}
