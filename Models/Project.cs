using System;
using System.Collections.Generic;
using System.Text;

namespace ManualForge.Models
{
    public sealed class Project
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Version { get; set; } = "1.0";
        public string? TemplateRelativePath { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<Module> Modules { get; set; } = [];
        public List<Procedure> Procedures { get; set; } = [];
        public List<Asset> Assets { get; set; } = [];
    }
}
