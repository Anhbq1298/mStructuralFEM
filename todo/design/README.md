# mStructuralFEM design documents

Status: proposal, 19 Dec 2026, written against `Anhbq1298/mStructuralFEM` at commit `e5033bb`. Decisions D1 to D10 are closed (`MASTER_PROMPT.md` §2).

Each document owns one subject and names how it is verified, including against other software, so every part can be checked from this stage on. Documents link to each other instead of repeating content.

**Where it lives.** The spec lives in the repository at `todo/`: `todo/MASTER_PROMPT.md` is the only entry point and this folder is `todo/design/`. Paths in these files that start with `docs/`, `src/`, `tests/` or `benchmarks/` are repository paths (for example `docs/Conventions`, `docs/Verification`, the ADRs in `docs/Architecture`). Decisions that change existing behaviour still get an ADR in the repository (for example the namespace rename, the PARDISO dependency, the new client project). Which agent does which task, and which of these files it loads, is in `MASTER_PROMPT.md` §0.1.

## Reading order

| Document | Owns | Read when |
|---|---|---|
| [../MASTER_PROMPT.md](../MASTER_PROMPT.md) | Entry point: objective, decisions, principles, core contracts, domain target, phases, rules | Always first |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Layers, project map, namespaces, dependency rules, process boundary, threading | Before adding a type or a project reference |
| [CLASS_MAP.md](CLASS_MAP.md) | Every key type: owner project, kind, identity, what it replaces | Before creating or moving a class |
| [MESHING.md](MESHING.md) | Analytical compiler: points → edges → regions, mappers, frames, quality, determinism | P7 |
| [solver/README.md](solver/README.md) | Solver folder: S1 DOFs, S2 stiffness, S3 linear static and backends, S4 modal, S5 P-Delta, S6 stiffness from a nonlinear case, S7 nonlinear static, S8 buckling and RSA, ill-conditioning, load case options | Phases P8 to P12, and P5 for load case data |
| [E2K_EXPORT.md](E2K_EXPORT.md) | Physical model → E2K for ETABS, conventions, mapping report, round trips | Every phase that adds a definition, assignment or load |
| [UI_FORMS_SPEC.md](UI_FORMS_SPEC.md) | Forms, dialogs, previews, menus, viewer styling and colours, form catalogue by phase | P6, and every phase with its forms |
| [ICONS.md](ICONS.md) and `icons/` | Original icon set by menu group, SVG conventions, icon-to-command map | P0b mockups, P6 |

## Verification against other software

| Part | Independent reference | Document |
|---|---|---|
| Elements | Closed-form beams, NAFEMS and MacNeal-Harder benchmarks, Scordelis-Lo | `MASTER_PROMPT.md` §7, [MESHING.md](MESHING.md) §7 |
| Mesh quality | gmsh on the same geometry (external tool, not linked) | [MESHING.md](MESHING.md) §7 |
| Linear algebra | SciPy, MATLAB or Octave on matrices from `dump-system` | `solver/S3_LINEAR_STATIC.md` |
| Backends | PARDISO against the managed LDLᵀ on every model | `solver/S3_LINEAR_STATIC.md` |
| Instability and ill-conditioning | ETABS analysis log on the same model, exported by E2K | [ILL_CONDITIONING.md](solver/ILL_CONDITIONING.md) §7 |
| Whole models | ETABS (and SAP2000 for frames) through E2K: reactions, mass, periods | [E2K_EXPORT.md](E2K_EXPORT.md) §7, `solver/S3_LINEAR_STATIC.md` |
| Architecture | `LayerRules` (NetArchTest) | [ARCHITECTURE.md](ARCHITECTURE.md) §7 |

Agreement with ETABS is evidence, not proof (`MASTER_PROMPT.md` §7). Differences are explained in `docs/Verification`, never tuned away.

## Status words

Every document is a proposal until its phase lands. Status per type and feature lives only in `Coverage.md` (Planned, Implemented, Integrated, Verified), not in these files.
