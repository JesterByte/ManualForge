using System;
using System.Collections.Generic;
using System.Text;

namespace ManualForge.Models
{
    public sealed class Module
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int SortOrder { get; set; }

        public Project Project { get; set; } = null!;
        public List<Scenario> Scenarios { get; set; } = [];
    }
}
