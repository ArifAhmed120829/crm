namespace CRM.Application.DTOs
{
    public class LeadScoreKPIDto
    {
        public int TotalLeads { get; set; }
        public int HotLeads { get; set; }
        public int WarmLeads { get; set; }
        public int ColdLeads { get; set; }
        public decimal AverageTotalScore { get; set; }
        public decimal AverageFirmographicScore { get; set; }
        public decimal AverageBehavioralScore { get; set; }
        
        // MQL Rate: % of leads with TS ≥ 40
        public decimal MQLRate { get; set; }
        
        // Lead Quality Index: Avg TS of closed-won / Avg TS of all
        public decimal? LeadQualityIndex { get; set; }
        
        // Average Time to Qualify (days from t_0 to TS ≥ 40)
        public decimal? AverageTimeToQualify { get; set; }
        
        // Score Decay Rate: % of HOT leads dropping to WARM/COLD
        public decimal? ScoreDecayRate { get; set; }
        
        // Band Lift Rate: % of WARM leads moving to HOT
        public decimal? BandLiftRate { get; set; }
        
        public DateTime CalculatedAt { get; set; }
    }

    public class LeadScoreDistributionDto
    {
        public List<ScoreBandDto> BandDistribution { get; set; } = new();
        public List<ScoreRangeDto> ScoreRanges { get; set; } = new();
    }

    public class ScoreBandDto
    {
        public string Band { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Percentage { get; set; }
        public decimal AverageScore { get; set; }
    }

    public class ScoreRangeDto
    {
        public string Range { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Percentage { get; set; }
    }

    public class LeadScoreVelocityDto
    {
        public Guid LeadId { get; set; }
        public string? LeadNumber { get; set; }
        public string? CompanyName { get; set; }
        public decimal CurrentScore { get; set; }
        public decimal? PreviousScore { get; set; }
        public decimal Velocity { get; set; }
        public string Band { get; set; } = string.Empty;
        public DateTime LastCalculatedAt { get; set; }
    }
}
