using System;
using System.Collections.Generic;
using System.Text;

namespace ManualForge.Models
{
    public sealed class Scenario
    {
        public int Id { get; set; }
        public int ModuleId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IncludeLogin { get; set; } = true;
        public int SortOrder { get; set; }

        public Module Module { get; set; } = null!;
        public List<Step> Steps { get; set; } = [];
    }
}
