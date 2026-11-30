; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
DK1001 | DevKit.Modules | Error | Module must be instantiable
DK1002 | DevKit.Settings | Error | Setting must be a partial property
DK1003 | DevKit.Settings | Error | Setting owner must derive DevKitSettings
DK1004 | DevKit.Navigation | Error | Duplicate route
DK1007 | DevKit.Settings | Warning | Unsupported setting default
DK1008 | DevKit.Navigation | Error | Route target must be a Reactor component
DK1009 | DevKit.Modules | Error | Service must be instantiable
DK1010 | DevKit.Modules | Error | Scoped service lifetime is not supported
DK1011 | DevKit.Navigation | Error | Multiple start routes
DK1012 | DevKit.Navigation | Error | Parameterized route cannot declare a navigation item
DK1013 | DevKit.Modules | Error | Service does not implement ServiceType
