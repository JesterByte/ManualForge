using System;
using System.Collections.Generic;
using System.Text;

namespace ManualForge.Models
{
    public sealed class Asset
    {
        public int Id { get; set; }
        public int ProjectId { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string RelativePath { get; set; } = string.Empty;
        public string Sha256 { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public Project Project { get; set; } = null!;
        public List<Step> Steps { get; set; } = [];
        public List<ProcedureStep> ProcedureSteps { get; set; } = [];
    }
}
