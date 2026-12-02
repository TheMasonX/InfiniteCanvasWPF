```

BenchmarkDotNet v0.15.8, Windows 10 (10.0.19045.6466/22H2/2022Update)
Intel Core i5-6600K CPU 3.50GHz (Skylake), 1 CPU, 4 logical and 4 physical cores
.NET SDK 10.0.302
  [Host]     : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3
  Job-EGSULU : .NET 10.0.10 (10.0.10, 10.0.1026.32716), X64 RyuJIT x86-64-v3

InvocationCount=1  IterationCount=10  RunStrategy=Throughput  
UnrollFactor=1  WarmupCount=3  

```
| Method                                | QueueDepth | Mean         | Error       | StdDev      | Allocated  |
|-------------------------------------- |----------- |-------------:|------------:|------------:|-----------:|
| **PublishInterestSet_EmptyQueue**         | **10**         |     **7.725 μs** |   **0.9127 μs** |   **0.4773 μs** |    **1.29 KB** |
| PublishInterestSet_AllVisible         | 10         |    54.578 μs |   7.6232 μs |   4.5365 μs |   27.12 KB |
| PublishInterestSet_NoneVisible        | 10         |    86.390 μs |  20.7283 μs |  13.7105 μs |    52.2 KB |
| PublishInterestSet_MixedVisibility    | 10         |   126.633 μs |  12.2953 μs |   7.3168 μs |   80.28 KB |
| DrainQueue_FifoFallback               | 10         |    58.150 μs |  10.3087 μs |   6.1345 μs |   39.09 KB |
| DrainQueue_VisiblePromoted            | 10         |    63.100 μs |  21.8200 μs |  14.4326 μs |   17.69 KB |
| FastScrollStress_ThreeCycles          | 10         |   226.344 μs |  38.7289 μs |  23.0470 μs |  129.76 KB |
| DrainQueue_PriorityDistanceOrdered    | 10         | 2,646.150 μs | 193.9566 μs | 101.4430 μs | 1293.22 KB |
| FastScrollStress_PriorityCenterChange | 10         | 5,660.380 μs | 809.2639 μs | 535.2780 μs | 2382.71 KB |
| **PublishInterestSet_EmptyQueue**         | **50**         |     **8.622 μs** |   **3.2572 μs** |   **1.9383 μs** |    **1.29 KB** |
| PublishInterestSet_AllVisible         | 50         |    58.388 μs |   9.8869 μs |   5.1711 μs |   26.23 KB |
| PublishInterestSet_NoneVisible        | 50         |    85.590 μs |  19.0236 μs |  12.5829 μs |    51.3 KB |
| PublishInterestSet_MixedVisibility    | 50         |   123.056 μs |  16.8348 μs |  10.0181 μs |    80.7 KB |
| DrainQueue_FifoFallback               | 50         |    67.889 μs |  18.3018 μs |  10.8911 μs |    38.6 KB |
| DrainQueue_VisiblePromoted            | 50         |   127.820 μs |  25.6841 μs |  16.9884 μs |   72.55 KB |
| FastScrollStress_ThreeCycles          | 50         |   210.070 μs |  37.8788 μs |  25.0545 μs |  126.04 KB |
| DrainQueue_PriorityDistanceOrdered    | 50         | 2,618.988 μs | 294.0714 μs | 153.8050 μs | 1256.13 KB |
| FastScrollStress_PriorityCenterChange | 50         | 5,788.238 μs | 623.4210 μs | 326.0612 μs |  2409.9 KB |
