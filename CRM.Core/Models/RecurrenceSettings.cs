using System;
using System.Collections.Generic;

namespace CRM.Core.Models
{
    public class RecurrenceSettings
    {
        public string RecurrencePattern { get; set; } = "Daily"; // Daily, Weekly, Monthly, Yearly
        public int RepeatEvery { get; set; } = 1;
        
        // For Weekly
        public List<string> SelectedDays { get; set; } = new List<string>();
        
        // For Monthly/Yearly
        public List<string> SelectedMonths { get; set; } = new List<string>();
        
        public string YearlyPatternType { get; set; } = "Weekday"; // Weekday, SpecificDate
        
        // For Weekday Pattern
        public string WeekdayOccurrence { get; set; } = "First"; // First, Second, Third, Fourth, Last
        public string WeekdayDay { get; set; } = "Monday";
        
        // For Specific Date Pattern
        public DateTime? SpecificPatternDate { get; set; }
        public string? SpecificDayOfMonth { get; set; }

        public DateTime StartDate { get; set; } = DateTime.Today;
        
        public string EndsOption { get; set; } = "Never"; // Never, OnDate
        public DateTime? EndDate { get; set; }
    }
}
