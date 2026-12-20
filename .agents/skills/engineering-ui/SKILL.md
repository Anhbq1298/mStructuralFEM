---
name: engineering-ui
description: Review native engineering workflows when modifying selection or editing.
---
Trace selection from src/Rendering/Viewport/PhysicalViewport.cs through src/Rendering/Viewport/SelectionService.cs to src/Presentation/Desktop/ViewModels/EditorViewModel.cs. Check identifiers, units and restraint labels against docs/DesignSystem/Interaction.md.
Exercise invalid input, edit, undo and stale result invalidation. Never encode engineering state by color alone. Finish with a screenshot and verified keyboard traversal.
