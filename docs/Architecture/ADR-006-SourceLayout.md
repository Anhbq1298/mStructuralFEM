# ADR-006 Physical source layout

## Status
Accepted in Phase 4.5. The folder layout is superseded by [ADR-010](ADR-010-CSharpLayout.md).

## Context
Previously the native assemblies were siblings under src and shared one namespace. Meshing depended on the persistence facade for snapshot checks. The elastic screen consumed an application record, and WPF drawing was compiled into the desktop host.

## Decision
Organize the source and solution by Hosts, Application, Design, Analysis and Core. Use [the native source map](INDEX.md) for exact paths and direct project edges. Keep the existing eight native project names and their solution IDs. Compile Units, Elements, Meshing, Results, DesignCodes and Viewport separately.

Core owns typed domain records, validation, canonical physical snapshot encoding, numerical utilities and SI constants. Results owns solver outputs and the Study contract. Meshing resolves snapshots without referring to file IO. Interop delegates snapshot validation and uses the shared encoding. AnalysisCases runs the existing stiffness, modal and response-spectrum paths. DesignCodes holds the existing elastic screen only. Application provides commands, session history and queries. Desktop hosts WPF views, and Viewport contains camera transforms, drawing and picking. The future MCP host has no executable.

## Consequences
Open the same solution and reload it if it was already open. Command-line project paths now start under src/Hosts. C# consumers must replace the former single Structural import with the appropriate layer namespaces and recompile. Existing desktop and CLI executable names are unchanged. The JSON field contract, polymorphic discriminators, digest algorithms, local axis rules and numerical coefficients remain unchanged. Project-level warnings and banned APIs apply to the new libraries.

The regression gate covers version 1 serialized bytes and the same pre-move version 2 model solved before and after the move. Compare both the linear and mass P-Delta CLI output files and browser benchmark reports byte for byte. Independently generated version 2 documents can differ because new imports allocate fresh identifiers.

## Alternatives
A solution-only rearrangement would leave the file tree flat. One project per command or view would add unnecessary build boundaries. Application commands, queries and session management remain folders of the same project.
