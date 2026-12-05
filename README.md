# ManualForge

**Create structured user manuals. Reuse instructions. Generate professional DOCX documents.**

ManualForge is an open-source Windows desktop application designed to simplify the creation and maintenance of user manuals.

It allows users to organize documentation into projects, modules, scenarios, and step-by-step instructions, attach screenshots, reuse common procedures, and generate Microsoft Word documents using customizable DOCX templates.

## Features

- [x] Project-based documentation management
- [x] Module-based user manuals
- [x] Scenario and step management
- [x] Screenshot attachments
- [x] Reusable procedures and instructions (such as *System Login*)
- [x] Custom DOCX templates with placeholder support
- [x] Automatic DOCX generation
- [x] Consistent document formatting (`Heading 1`, `Normal`, `Caption`, and aspect-ratio-scaled screenshots)
- [ ] Screenshot deduplication
- [ ] Multiple manual generation

## Technology Stack

| Component | Technology |
|---|---|
| Desktop UI | WinUI 3 |
| Language | C# |
| Framework | .NET |
| Architecture | MVVM (`CommunityToolkit.Mvvm`) |
| Database | SQLite |
| Data Access | Entity Framework Core |
| Document Generation | Open XML SDK |

## Getting Started

1. Clone the repository and open the solution in Visual Studio (with the **Windows App SDK / WinUI 3** workload installed).
2. Build and run the `ManualForge` project.
3. Create a project and upload a `.docx` template—or use the ready-made sample template included at [`samples/ManualForge_Sample_Template.docx`](samples/ManualForge_Sample_Template.docx).
4. Add modules, reusable procedures (such as `System Login`), scenarios, steps, and screenshots.
5. Open **Generate Manual** to export the `.docx` user manual (defaults to `Documents\ManualForge\Manuals\`).

## Template Placeholders

A ready-to-use template is provided in [`samples/ManualForge_Sample_Template.docx`](samples/ManualForge_Sample_Template.docx). You can also use your own `.docx` template with any of the following placeholders in the cover page, headers, or footers:

| Placeholder | Replaced With |
|---|---|
| `{{PROJECT_NAME}}` | Project name (uppercase) |
| `{{MODULE_TITLE}}` | `<MODULE_NAME> OPERATIONAL MANUAL` (uppercase) |
| `{{MODULE_NAME}}` | Module name (uppercase) |
| `{{PROJECT_VERSION}}` | Project version (e.g., `1.0`) |
| `{{GENERATION_DATE}}` | Generation date (uppercase, e.g., `DECEMBER 5, 2026`) |

## Project Status

Core MVP functionality is implemented and operational.

Additional post-MVP enhancements such as screenshot deduplication and batch module generation are planned.

## License

ManualForge is licensed under the MIT License.

See [LICENSE](LICENSE) for details.

## Contributing

Contributions, bug reports, and feature suggestions are welcome.

See [CONTRIBUTING.md](CONTRIBUTING.md) for contribution guidelines.