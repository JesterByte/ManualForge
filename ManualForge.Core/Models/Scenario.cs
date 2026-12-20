namespace ManualForge.Core.Models
{
    public sealed class Scenario
    {
        public int Id { get; set; }
        public int ModuleId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsTemplate { get; set; }
        public int? BaseTemplateScenarioId { get; set; }
        public int SortOrder { get; set; }

        public Module Module { get; set; } = null!;
        public Scenario? BaseTemplateScenario { get; set; }
        public List<Scenario> DerivedScenarios { get; set; } = [];
        public List<Step> Steps { get; set; } = [];
    }
}
