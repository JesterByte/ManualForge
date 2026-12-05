using System;
using System.Collections.Generic;
using System.Text;

namespace ManualForge.Models
{
    public sealed class Step
    {
        public int Id { get; set; }
        public int ScenarioId { get; set; }
        public string Instruction { get; set; } = string.Empty;
        public int? ScreenshotId { get; set; }
        public string? Caption { get; set; }
        public int SortOrder { get; set; }

        public Scenario Scenario { get; set; } = null!;
        public Asset? Screenshot { get; set; }
    }
}
