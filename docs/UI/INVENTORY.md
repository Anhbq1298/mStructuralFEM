# UI inventory and gap list

Audit of the desktop at commit 4803178 against [the forms specification](../../todo/design/UI_FORMS_SPEC.md). It lists what exists and what is missing. The specification stays the only target.

## Existing windows

| Window or view | Built in | Purpose | Future place |
|---|---|---|---|
| PhysicalEditor | XAML and code | Main physical editor | Main window, kept and extended |
| Shell | Removed | Truss and study workspace | Replaced by PhysicalEditor in ADR-015 |
| BuildingWindow | Code | Read-only building results | Results panel, MP-P9 |
| MemberPanel | Code | Member inventory | Database tables, MP-P9 |
| SourceInspector | Code | Imported ETABS properties | Information forms |
| Property panel | XAML | Edits the selected object | Typed forms, replaced PropertyEditor in ADR-017 |
| Frame information | Code | Geometry and assignments of one frame | Views/Information/Frame |

## Main window

| Item | Today | Gap |
|---|---|---|
| Menu | File to Help in ETABS order, with Detailing and Options | Specification omits Detailing and Options in the menu bar. Options is needed for colours. |
| Unavailable commands | Shown disabled with a tooltip | Specification hides items until their form is registered |
| Toolbar | File, history, zoom, run | No model lock. Glyph font instead of the icon set. |
| Drawing rail | Select, point, frame, column, floor, wall, precise entry | Matches the Draw tools. Quick draw is MP-P4. |
| Model Explorer | Model, Objects and Properties tabs | No load cases, combinations or groups. Double-click opens no form. |
| Viewport | Plan and 3D | No elevation view, grid lines or bubbles from a grid definition |
| Status bar | Messages, counts, summary | No story mode, snap state, cursor coordinates or unit set |
| Results and table panels | Separate window | Not docked |

## Load forms

| Form | Today | Gap |
|---|---|---|
| Define Load Patterns | Menu item reveals a read-only tree node | No manager, type, self-weight or lateral editing |
| Define Load Cases | Disabled menu item | No form and no case data in the model. Cases exist only in the CLI batch file. |
| Define Load Combinations | Disabled menu item | No form and no combination data in the model |

## Layouts for the three load forms

```
Define Load Patterns
+----------------------------------------------+-----------------------+
| Name   | Type   | Self-weight | Lateral      | Add                   |
| DEAD   | Dead   | 1           | None         | Modify lateral load   |
| WX     | Wind   | 0           | Diaphragm    | Delete                |
+----------------------------------------------+-----------------------+
                                               [ OK ]  [ Cancel ]

Load Case
Name [ DEAD       ]   Type [ Linear static v ]   Mass source [ Self mass v ]
Initial stiffness [ Zero initial conditions v ]  P-Delta [ None v ]
| Load type | Name | Scale factor |              Add | Modify | Delete
(type-specific group, unavailable options disabled with a reason)
                                               [ OK ]  [ Cancel ]

Load Combination
Name [ ULS1      ]   Type [ Linear additive v ]
| Case or combination | Scale factor |           Add | Modify | Delete
[ Generate EN 1990 ]                           [ OK ]  [ Cancel ]
```

## Choices made without separate review

The owner asked for uninterrupted work on 19 December 2026, so these were not approved one by one.

- Keep Options in the menu bar, because colour preferences live there.
- Hide unavailable items as their menus move to FormRegistry. Until then they stay disabled with a tooltip.
- Build the three load forms with their data in MP-P5.
