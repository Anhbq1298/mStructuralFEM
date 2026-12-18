---
name: structural-model
description: Guide structural-model changes and reviews in the native application.
---
Use when changing structural-model behavior. Start with src/mStructural.Model and tests/Verification. Read docs/Architecture/ADR-002-UnitSystem.md.
Validate IDs, references and dimensions before committing immutable edits. Before completion, round-trip valid models and reject malformed inputs. Record limitations in tasks.json.
