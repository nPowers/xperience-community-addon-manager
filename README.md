# Xperience Community: Add-on Manager

[![CI: Build and Test](https://github.com/nPowers/xperience-community-addon-manager/actions/workflows/ci.yml/badge.svg)](https://github.com/nPowers/xperience-community-addon-manager/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/XperienceCommunity.AddonManager)](https://www.nuget.org/packages/XperienceCommunity.AddonManager)

## Description

An **Add-on manager** application for the Xperience by Kentico administration. It lists the community add-ons
installed in your application (not the Kentico platform packages), checks NuGet for newer versions, links to the
release information, and, for a dedicated role on a developer machine, hands a selected update to an AI coding
agent (Claude Code) or opens the repository in VS Code with ready-made instructions.

![Add-on manager listing installed add-ons with their NuGet update status](images/Add-OnManager.png)

The list is computed from the application's own `.deps.json`, so the versions shown are the exact NuGet versions
the app was built with. Assembly versions are ignored, because some packages never bump them. Xperience's own
Modules application has no version column, which is the gap this application fills.

No database objects are installed except one role (`AIAdmin` by default) that gates the agent launch actions.


### Limitations

- The agent launch actions are **Windows-only** and require `claude` (Claude Code) or `code` (VS Code) on the PATH
  of the process that runs the site. The GitHub Copilot CLI is detected and reported, but not launched.
- The update check needs outbound HTTPS to `api.nuget.org`. Private feeds are not queried.
- Xperience dashboard tiles are static, so there is no badge on the tile. The signal lives inside the application.

## Requirements

### Library Version Matrix

| Xperience Version | Library Version |
| ----------------- | --------------- |
| >= 31.10.3        | 1.0.0           |

### Dependencies

- [ASP.NET Core 10.0](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)
- [Xperience by Kentico](https://docs.kentico.com)

## Package Installation

Add the package to your application using the .NET CLI

```powershell
dotnet add package XperienceCommunity.AddonManager
```

## Quick Start

Register the application in `Program.cs`:

```csharp
using XperienceCommunity.AddonManager.DependencyInjection;

builder.Services.AddXperienceCommunityAddonManager(options =>
{
    // Optional. Users added to the agent role at startup (idempotent).
    options.AgentRoleBootstrapMembers.Add("administrator");

    // Optional. Your own workflow; placeholders {Packages}, {RepositoryRoot}, {BranchName}.
    options.PromptTemplate = "...";
});
```

Start the application. The **Add-on manager** appears under **Development** for roles with the **View** permission
on it. Open it, and the installed add-ons are listed with their NuGet status.

## Full Instructions

View the [Usage Guide](./docs/Usage-Guide.md) for the column reference, the agent launch gate, every option, and
the security notes.

## Contributing

Instructions and technical details for contributing to this project are in
[Contributing Setup](./docs/Contributing-Setup.md). Report bugs and ideas as
[GitHub issues](https://github.com/nPowers/xperience-community-addon-manager/issues).

## License

Distributed under the MIT License. See [`LICENSE.md`](./LICENSE.md) for more information.

## Support

This is a community project maintained by its contributors. It is not a Kentico product and is not covered by
Kentico's support policies. Please report problems and ideas as
[GitHub issues](https://github.com/nPowers/xperience-community-addon-manager/issues).
