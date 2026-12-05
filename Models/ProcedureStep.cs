using System;
using System.Collections.Generic;
using System.Text;

namespace ManualForge.Models
{
    public sealed class ProcedureStep
    {
        public int Id { get; set; }
        public int ProcedureId { get; set; }
        public string Instruction { get; set; } = string.Empty;
        public int? ScreenshotId { get; set; }
        public string? Caption { get; set; }
        public int SortOrder { get; set; }

        public Procedure Procedure { get; set; } = null!;
        public Asset? Screenshot { get; set; }
    }
}
