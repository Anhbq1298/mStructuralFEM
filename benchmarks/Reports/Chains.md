# Release sample
Single xUnit run, .NET 10 Windows, no controlled warmup. Sequential unit bars, one free axial equation each, single end load, natural order. Solve includes validation and recovery. Thread allocations exclude model setup. No inference about frame or shell performance.

Free equations | ms | Allocated bytes | Peak free imbalance N
---|---|---|---
1000 | 1.85 | 1483696 | 1.735e-10
10000 | 61.50 | 15023912 | 1.388e-9
50000 | 107.11 | 72807952 | 1.11e-8
100000 | 393.98 | 152633928 | 2.22e-8
