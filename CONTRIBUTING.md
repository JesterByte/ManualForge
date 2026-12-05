# Contributing to ManualForge

Thank you for your interest in contributing to ManualForge!

ManualForge is an open-source Windows desktop application for creating structured user manuals and generating professional DOCX documents using reusable procedures, screenshots, and customizable templates.

Contributions of all kinds are welcome, including bug reports, feature suggestions, documentation improvements, and code contributions.

## Table of Contents

- [Getting Started](#getting-started)
- [Development Environment](#development-environment)
- [Project Structure](#project-structure)
- [Development Guidelines](#development-guidelines)
- [Reporting Bugs](#reporting-bugs)
- [Suggesting Features](#suggesting-features)
- [Submitting Changes](#submitting-changes)
- [Code Style](#code-style)
- [Pull Request Guidelines](#pull-request-guidelines)
- [License](#license)

## Getting Started

Before contributing, check the existing GitHub Issues and Pull Requests to see whether someone is already working on the same problem.

For significant changes, open an issue first to discuss the proposed implementation.

This helps keep contributions aligned with the project's direction and avoids unnecessary work.

## Development Environment

ManualForge is a Windows desktop application.

The development environment requires:

- Windows 10 or later (supported Windows versions).
- Visual Studio 2022 or later.
- .NET SDK compatible with the project.
- Windows App SDK.
- Git.

The project uses the following technologies:

| Component | Technology |
|---|---|
| Desktop UI | WinUI 3 |
| Programming Language | C# |
| Architecture | MVVM |
| Database | SQLite |
| Data Access | Entity Framework Core |
| Document Generation | Open XML SDK |

### Building the Project

1. Fork the repository.
2. Clone your fork.
3. Open `ManualForge.sln` in Visual Studio.
4. Restore NuGet dependencies.
5. Build the solution.
6. Run the application.

```bash
git clone https://github.com/JesterByte/ManualForge.git

cd ManualForge
```

## Project Structure

ManualForge follows a layered architecture with a clear separation of responsibilities.

```text
ManualForge/
├── src/
│   ├── ManualForge.App/
│   ├── ManualForge.Domain/
│   ├── ManualForge.Application/
│   └── ManualForge.Infrastructure/
│
├── tests/
│   ├── ManualForge.Domain.Tests/
│   ├── ManualForge.Application.Tests/
│   └── ManualForge.Infrastructure.Tests/
│
├── docs/
├── .github/
├── LICENSE
├── README.md
└── ManualForge.sln
```

The structure may evolve as the project develops.

## Development Guidelines

Please follow these principles when contributing:

### 1. Keep It Simple

Prefer straightforward, maintainable implementations over unnecessary abstractions or complicated patterns.

Avoid introducing dependencies unless they provide clear value.

### 2. Respect Separation of Concerns

- Views should handle presentation.
- ViewModels should manage UI state and interactions.
- Application services should coordinate application workflows.
- Domain entities should represent business concepts.
- Infrastructure should handle external concerns such as database access, filesystem operations, and DOCX generation.

Avoid placing business logic directly inside Views or UI event handlers.

### 3. Preserve Existing Functionality

Avoid introducing breaking changes without a clear reason.

When modifying existing functionality, consider its impact on other parts of the application.

### 4. Handle Errors Properly

Do not silently ignore exceptions.

Provide meaningful error messages and handle expected failure scenarios, especially when working with:

- SQLite databases.
- File operations.
- Screenshot storage.
- DOCX templates.
- Document generation.

### 5. Protect User Data

ManualForge stores documentation projects and associated assets locally.

Contributions must not introduce unnecessary data loss risks.

Be particularly careful with:

- Shared screenshot assets.
- File deletion.
- Database migrations.
- Template replacement.
- Project deletion.

### 6. Keep DOCX Generation Reliable

Document generation is a core feature of ManualForge.

Changes involving Open XML SDK must preserve document integrity and avoid damaging existing templates.

Test generated documents using Microsoft Word or a compatible document viewer whenever practical.

## Reporting Bugs

If you encounter a bug, open a GitHub Issue.

Include the following information:

- A clear and descriptive title.
- Steps to reproduce the issue.
- Expected behavior.
- Actual behavior.
- Relevant error messages or logs.
- Screenshots, if applicable.
- Operating system and application version.

Please avoid attaching proprietary documents, company screenshots, personal information, or other sensitive files.

Use synthetic examples when reporting documentation or template-related issues.

## Suggesting Features

Feature suggestions are welcome.

When proposing a feature, explain:

1. The problem it solves.
2. Why the feature would be useful.
3. How you expect it to work.
4. Any possible drawbacks or alternative approaches.

Keep suggestions focused on improving documentation creation, reuse, and document generation.

Large features should be discussed before implementation.

## Submitting Changes

Follow this workflow when contributing code:

1. Fork the repository.
2. Create a branch for your changes.
3. Implement your changes.
4. Build the solution.
5. Run relevant tests.
6. Commit your changes.
7. Push your branch.
8. Open a Pull Request.

### Branch Naming

Use descriptive branch names.

Examples:

```text
feature/screenshot-deduplication
feature/docx-template-management
fix/image-aspect-ratio
fix/document-generation-error
docs/update-installation-guide
```

### Commit Messages

Write clear and descriptive commit messages.

Examples:

```text
feat: add project management
feat: implement screenshot upload
feat: generate module user manuals
fix: preserve image aspect ratio
fix: handle missing template files
docs: update getting started guide
test: add document generation tests
```

Use the following prefixes where appropriate:

- `feat:` New functionality.
- `fix:` Bug fixes.
- `docs:` Documentation changes.
- `refactor:` Code improvements without changing behavior.
- `test:` Test additions or modifications.
- `chore:` Maintenance tasks.

## Code Style

Please maintain consistency with the existing codebase.

General guidelines:

- Follow standard C# naming conventions.
- Use PascalCase for public types and members.
- Use camelCase for local variables and parameters.
- Use descriptive names.
- Prefer asynchronous APIs for I/O operations.
- Avoid unnecessary comments.
- Add comments when explaining non-obvious implementation decisions.
- Avoid large methods with multiple unrelated responsibilities.
- Keep nullable reference types and compiler warnings in mind.
- Avoid introducing unnecessary dependencies.

Follow the existing formatting and naming conventions when modifying established code.

## Pull Request Guidelines

Before submitting a Pull Request:

- Ensure the solution builds successfully.
- Run relevant automated tests.
- Verify that existing functionality still works.
- Provide a clear description of the changes.
- Reference related GitHub Issues.
- Include screenshots for UI changes when appropriate.
- Include sample output or test evidence for DOCX generation changes when practical.

Keep Pull Requests focused.

A Pull Request should ideally address one feature, bug, or improvement rather than combining unrelated changes.

Changes affecting database schemas should include the necessary migrations or schema updates.

Changes affecting document generation should include appropriate validation or tests whenever possible.

## License

By contributing to ManualForge, you agree that your contributions will be licensed under the project's [MIT License](LICENSE).

You retain the copyright to your contributions while granting the rights provided by the MIT License.

---

Thank you for helping improve ManualForge!

Every contribution, whether a bug report, documentation improvement, or code change, helps make the project better.
