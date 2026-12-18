# Internal units

Use SI throughout the model, solver and numeric files. Length and translation use m, section area m², second moments and torsion constant m⁴, mass kg, force N, moment N·m, pressure and elastic moduli Pa, rotation rad and period s. Weight density is N/m³. Mass density is kg/m³.

The supported N–mm input profile scales lengths by 10⁻³, stresses by 10⁶ and weight densities by 10⁹. Browser kN and kN·m summaries scale by 1000. Convert at the boundary once. Display parsing follows user culture. Persist JSON numbers. See [ADR-002](../Architecture/ADR-002-UnitSystem.md).
