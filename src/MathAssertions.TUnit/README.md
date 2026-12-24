# MathAssertions.TUnit

[![NuGet](https://img.shields.io/nuget/v/MathAssertions.TUnit.svg)](https://www.nuget.org/packages/MathAssertions.TUnit/)
[![Downloads](https://img.shields.io/nuget/dt/MathAssertions.TUnit.svg)](https://www.nuget.org/packages/MathAssertions.TUnit/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512BD4.svg)](https://dotnet.microsoft.com/download/dotnet/10.0)

> **Scope:** Test projects only. Not intended for production code.

> Part of the **[DotNetAssertions](https://dotnetassertions.dev)** family of assertion extensions for TUnit.

TUnit-native math assertion library for .NET. Covers tolerance comparisons, sequences, statistics, linear algebra, number theory, and 3D geometry. The tolerance comparisons handle NaN and infinity explicitly. AOT-compatible, no runtime reflection in the assertion path.

> **Full documentation, "Why component-wise rather than Euclidean", cookbook, design notes, and roadmap:** [github.com/JohnVerheij/MathAssertions.TUnit](https://github.com/JohnVerheij/MathAssertions.TUnit)

## Status

The mathematical-assertion surface is exposed as fluent extensions over TUnit's `Assert.That(value).Method(...)`. ~85 fluent entry points across thirteen adapter classes covering scalar tolerance comparisons, the `System.Numerics` compound types (vector / quaternion / matrix / plane / complex), `double[]` / `float[]` element-wise comparison with null-array guards, sequence properties, descriptive statistics, linear-algebra invariants, integer number theory, and a 3D-geometry surface covering containment, closest-point distance, ray intersection, and pointcloud aggregates. v0.2.0 adds rich per-component / per-cell delta rendering to every compound `IsApproximatelyEqualTo` failure message plus `HasAxisAngleApproximately` on `Quaternion`. v0.3.0 adds the `MathAssertions.Render` namespace with `PoseRenderer` for turning a position / orientation pose into deterministic, snapshot-friendly text. v0.4.0 adds `IsPoseApproximatelyEqualTo` (and the `Matrix4x4` overload `IsRigidTransformApproximatelyEqualTo`), comparing a pose's position and orientation in one call with separate position (Euclidean distance) and rotation (geodesic degrees) tolerances and a combined failure diagnostic.

## Install

```bash
dotnet add package MathAssertions.TUnit
```

`MathAssertions` (the framework-agnostic core) comes transitively. **Requirements:** TUnit 1.95.10 or later, .NET 10 or .NET 11.

The source-generated entry point (`IsApproximatelyEqualTo` on `Vector3`) auto-imports via `TUnit.Assertions.Extensions`. The additional `using` you typically need is `System.Numerics` for the value type itself, plus `MathAssertions.Geometry3D` when you construct the geometry primitives (`Sphere`, `Ray3D`, ...). If you call `MathTolerance.IsApproximatelyEqual` directly from a `[GenerateAssertion]` extension on a private domain type, add `MathAssertions` to your `GlobalUsings.cs`:

```csharp
global using MathAssertions;
```

## Quick start

```csharp
using System.Numerics;

[Test]
public async Task ComputedPositionIsApproximatelyAtTarget(CancellationToken ct)
{
    Vector3 target = new(0.300f, 0.150f, 0.450f);
    Vector3 actual = SolveTrajectory(input);

    await Assert.That(actual).IsApproximatelyEqualTo(target, tolerance: 1e-3);
}
```

## Entry points

The fluent surface, organized by adapter class:

| Class | Coverage |
|---|---|
| `ScalarAssertions` | `IsApproximatelyEqualTo`, `IsAngleApproximatelyEqualTo` (degrees, wrapping at 360) and `IsCloseInUlpsTo` for `double` and `float`; `IsRelativelyAndAbsolutelyCloseTo`, `IsNonNegativeFinite`, `IsProbability`, `IsPercentage`, and `HasRoundtripIdentity` for `double` only. |
| `VectorAssertions` | `IsApproximatelyEqualTo` for `Vector2`/`Vector3`/`Vector4`; `Vector3.HasMagnitudeApproximately`, `IsNormalized` (a failure names the length; v0.7.0+). |
| `TupleAssertions` *(v0.7.0+)* | `IsApproximatelyEqualTo` for `(x, y, z)` and `(x, y, z, w)` tuples of `double` (expected values of type `float`, `int` or `long` convert), compared in `double`: for a coordinate carried by a type that is not a `System.Numerics` vector. |
| `QuaternionAssertions` | `IsApproximatelyEqualTo`, `IsRotationallyEquivalentTo` (SO(3) double-cover), `HasAxisAngleApproximately` (axis-angle form; v0.2.0+), `IsIdentity`, `IsNormalized` (a failure names the length; v0.7.0+). |
| `PoseAssertions` | `(Vector3, Quaternion).IsPoseApproximatelyEqualTo` and `Matrix4x4.IsRigidTransformApproximatelyEqualTo`: pose / rigid-transform equality with separate position (Euclidean distance) and rotation (geodesic degrees) tolerances, plus a combined failure diagnostic (v0.4.0+). `rotationToleranceDegrees` is an angle, not a per-component quaternion delta; do not port a component epsilon into it (see the migration note in the main README). |
| `MatrixAssertions` | `Matrix4x4.IsApproximatelyEqualTo` plus the full invariant surface: `IsSymmetric`, `IsOrthogonal`, `IsRotation` (proper rotation: orthogonal, last column `0, 0, 0, 1`, determinant +1), `IsIdentity`, `HasDeterminantApproximately`, `HasTraceApproximately`, `IsInvertible`. |
| `PlaneAssertions` | `IsApproximatelyEqualTo`, `IsGeometricallyEquivalentTo` (sign-flip equivalence). |
| `ComplexAssertions` | `IsApproximatelyEqualTo`. |
| `ArrayAssertions` | `double[]` / `float[]` element-wise `IsApproximatelyEqualTo` with `ArgumentNullException` on null arrays. |
| `SequencesAssertions` | Monotonicity, `IsBounded`, `IsArithmeticProgression`, `IsGeometricProgression`, `ConvergesTo`, `IsCauchyConvergent`, generic `HasLength`, `HasMinLength` over `T[]`. |
| `StatisticsAssertions` | `HasMean/Variance/StdDev/Sum/Median/PercentileApproximately`, `IsWithinSigmasOfMean`, `AreAllWithinSigmasOfMean`. |
| `LinearAlgebraAssertions` | `Vector3.IsOrthogonalTo`, `IsParallelTo` (scale-invariant; v0.5.0+), `HasAngleBetweenApproximately` (v0.5.0+); `Vector3[].AreLinearlyIndependent`. |
| `NumberTheoryAssertions` | `long`-integer predicates: `IsDivisibleBy`, `IsPrime`, `IsCoprimeWith`, `IsPowerOf`, `IsPerfectSquare`, `IsCongruentTo`. |
| `Geometry3DAssertions` | Triangle / point-set property predicates, containment (point/box/sphere/OBB/convex hull), predicate-style `HasDistanceFromPlane/Segment/Triangle`, ray-plane/sphere/triangle/AABB intersection, pointcloud aggregates. |

`IsFinite()` for `double`/`float` is provided by TUnit's built-in `DoubleAssertionExtensions`/`SingleAssertionExtensions`; this package does not duplicate it.

## Cookbook

### Pattern: comparing quaternions

`IsApproximatelyEqualTo` is component-wise. Two unit quaternions `q` and `-q` represent the same physical rotation but fail component-wise comparison. If the production code may emit either sign of a unit quaternion (calibration outputs, slerp interpolation, normalization that picks a sign), use `IsRotationallyEquivalentTo`:

```csharp
[Test]
public async Task RotationOutputMatchesExpected(CancellationToken ct)
{
    Quaternion expected = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4);
    Quaternion actual = SolveOrientation(input);  // may emit ±expected

    // Component-wise: fails if SolveOrientation returned -expected
    // await Assert.That(actual).IsApproximatelyEqualTo(expected, tolerance: 1e-6);

    // Rotational: treats q and -q as the same rotation
    await Assert.That(actual).IsRotationallyEquivalentTo(expected, tolerance: 1e-6);
}
```

Use `IsApproximatelyEqualTo` when component identity matters (serialization roundtrips, exact storage formats). Use `IsRotationallyEquivalentTo` when geometric meaning matters (physical orientations, rotations applied to vectors).

### Pattern: comparing planes

`IsApproximatelyEqualTo` is component-wise on the plane equation `(n.X, n.Y, n.Z, d)`. The same geometric plane has two valid representations: `(n, d)` and `(-n, -d)`. If the production code constructs planes via different paths (three-point, normal-and-distance, normal-and-point), the sign of the normal may differ between expected and actual without changing the plane. Use `IsGeometricallyEquivalentTo`:

```csharp
[Test]
public async Task GroundPlaneMatchesExpected(CancellationToken ct)
{
    Plane expected = new(Vector3.UnitY, -1.0f);  // y = 1
    Plane actual = ComputeGroundPlane(input);    // could be (UnitY, -1) or (-UnitY, 1)

    await Assert.That(actual).IsGeometricallyEquivalentTo(expected, tolerance: 1e-6);
}
```

Use `IsApproximatelyEqualTo` when normal direction is observable in the consumer (winding-aware shading, half-space convention). Use `IsGeometricallyEquivalentTo` when only the plane's geometry is observable.

### Verifying invertible transformations: `HasRoundtripIdentity`

When a transformation is invertible, the framework-agnostic `MathTolerance.HasRoundtripIdentity(double input, Func<double,double> forward, Func<double,double> backward, double tolerance)` checks that `backward(forward(input))` lands back at `input` within tolerance. The primitive is `double`-only on purpose; consumers wrap their own typed inputs.

```csharp
// Sin / Asin compose back to the input.
await Assert.That(MathTolerance.HasRoundtripIdentity(
    0.42, Math.Sin, Math.Asin, tolerance: 1e-12)).IsTrue();

// Degree / radian conversion.
await Assert.That(MathTolerance.HasRoundtripIdentity(
    45.0,
    d => d * Math.PI / 180.0,
    r => r * 180.0 / Math.PI,
    tolerance: 1e-12)).IsTrue();
```

For typed inputs (vector / quaternion / serializer pair), compose `[GenerateAssertion]` on your own type rather than chaining `HasRoundtripIdentity`. The primitive is intentionally `double`-only so the family does not lock in a particular cross-type roundtrip surface.

### Pattern: detecting an unpopulated zero quaternion

A zero-valued quaternion (all four components zero, length zero) is a valid in-memory state but not a valid rotation. Common cases: a protobuf default for an unpopulated `Quaternion` field, an in-construction calibration output that has not yet been written, an explicit "no rotation set" sentinel.

The BCL exposes `Quaternion.Zero`. The existing component-wise comparison handles the assertion without a specialized API:

```csharp
[Test]
public async Task UnpopulatedRotationIsZeroSentinel(CancellationToken ct)
{
    Quaternion actual = ReadRotationFromMessage(message);

    await Assert.That(actual).IsApproximatelyEqualTo(Quaternion.Zero, tolerance: 1e-9);
}
```

This reads as "the quaternion is approximately the zero quaternion" and fails for any rotation including the identity rotation `Quaternion.Identity` (which has `W = 1`).

## NaN and infinity semantics

The fluent extensions match the underlying `MathTolerance` semantics, which match TUnit's `IsCloseTo` primitive:

| Both | Comparison | Result |
|---|---|---|
| NaN | NaN | `true` (under any valid tolerance) |
| One NaN, other not | (anything) | `false` |
| Same-sign infinity | (anything) | `true` |
| Opposite-sign infinity | (anything) | `false` |
| Finite | `Math.Abs(a - b) <= tolerance` | as expected |
| Tolerance is NaN or negative | (anything) | `ArgumentOutOfRangeException` at call time |

For compound types (`Vector2`/`Vector3`/`Vector4`, `Quaternion`, `Matrix4x4`, `Plane`, `Complex`), every component pair is evaluated against this table; the assertion passes iff every pair passes. This table describes the tolerance comparisons. The checks that test a bound fail on NaN instead of passing (pose position, pointcloud on-plane and on-sphere, convex-hull containment, monotonic sequences, collinear and coplanar, ray-box intersection), and `IsAngleApproximatelyEqualTo` never matches a NaN or infinite angle. The statistics assertions state their NaN behavior and the unit of each tolerance in the [main README](https://github.com/JohnVerheij/MathAssertions.TUnit#statistics-nan-and-tolerance-units).

## Extending to your own types

Add tolerance assertions for your own domain types via a one-line `[GenerateAssertion]` extension calling `MathTolerance.IsApproximatelyEqual` on each component. The package never sees your private types.

```csharp no-compile
using MathAssertions;
using TUnit.Assertions.Attributes;

file static class PositionAssertions
{
    [GenerateAssertion(
        ExpectationMessage = "to be approximately equal to {expected} within tolerance {tolerance}",
        InlineMethodBody = true)]
    public static bool IsApproximatelyEqualTo(this MyPosition value, MyPosition expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value.AsVector3(), expected.AsVector3(), tolerance);
}
```

## Failure diagnostics

A failed assertion is reported by TUnit as `Expected {expectation}` followed by `but {message}`. The compound `IsApproximatelyEqualTo` assertions have no fixed expectation text of their own, so TUnit uses "to satisfy" plus the method and its arguments. The message carries the detail: for a `Vector3` it contains the expected value, the tolerance, the actual value, the per-component delta (full `G` precision, not rounded), and the components that exceeded the tolerance. Matrices, arrays, rotation, plane, axis-angle, and pose assertions use their own layouts.

[Full failure-diagnostics examples, design notes, stability intent, and roadmap on GitHub.](https://github.com/JohnVerheij/MathAssertions.TUnit#failure-diagnostics)

## Analyzers

This package ships an analyzer for test code with one rule and its code fix (since v0.8.0). The rule is information by default: the IDE shows it as a suggestion with the fix, and it does not fail a build that treats warnings as errors. A blanket `dotnet_analyzer_diagnostic.severity = warning` in `.editorconfig` raises it to a warning too, as it does every analyzer rule that is enabled by default and has no more specific severity entry; `dotnet_diagnostic.MATHA001.severity = suggestion`, an entry for the rule, takes precedence over it and keeps the rule informational. Raise it in `.editorconfig` to enforce it.

| Rule | Severity | Reports | Code fix |
|---|---|---|---|
| `MATHA001` | Info | Consecutive tolerance assertions on `v.X`, `v.Y`, ... (`IsEqualTo(e).Within(t)` or `IsApproximatelyEqualTo(e, t)`) that together assert every component of one `Vector2`, `Vector3`, `Vector4`, `Quaternion`, or value with `double` `X`, `Y`, `Z` (and `W`) | One `IsApproximatelyEqualTo` on the value, or on the tuple of its `double` components |

```csharp
// Reported:
await Assert.That(actual.X).IsEqualTo(target.X).Within(tolerance);
await Assert.That(actual.Y).IsEqualTo(target.Y).Within(tolerance);
await Assert.That(actual.Z).IsEqualTo(target.Z).Within(tolerance);

// The fix:
await Assert.That(actual).IsApproximatelyEqualTo(new Vector3(target.X, target.Y, target.Z), tolerance);
```

The single assertion evaluates every expected value before it checks any component, so the rule reports a group only when every expected value is free of side effects and every one but the first statement's cannot throw: an integer division, `Math.Clamp` or a read through a reference that the compiler's nullable analysis does not know to be not `null` before the statements, in a later statement, leaves the group alone, as its exception would take the place of an earlier statement's failure.

The failure lists the delta of every component instead of stopping at the first. The fix checks the same tolerance per component, except in these edge cases, where the single assertion is stricter than `Within`: a `float` difference that `Within`'s `float` subtraction rounded onto the tolerance now fails (the difference is formed in `double`); a negative or NaN tolerance now throws `ArgumentOutOfRangeException`; and an infinite tolerance no longer matches an infinity with a finite value or with the opposite infinity, for `float` and `double` components.

[What the rule matches, what it leaves alone, and how to configure it, on GitHub.](https://github.com/JohnVerheij/MathAssertions.TUnit#analyzers)

## Family

Part of an assertion family for TUnit:

- [LogAssertions.TUnit](https://github.com/JohnVerheij/LogAssertions.TUnit)
- [SnapshotAssertions.TUnit](https://github.com/JohnVerheij/SnapshotAssertions.TUnit)
- [TimeAssertions.TUnit](https://github.com/JohnVerheij/TimeAssertions.TUnit)
- [JsonAssertions.TUnit](https://github.com/JohnVerheij/JsonAssertions.TUnit)
- [SseAssertions.TUnit](https://github.com/JohnVerheij/SseAssertions.TUnit)
- [GrpcAssertions.TUnit](https://github.com/JohnVerheij/GrpcAssertions.TUnit)
- [TracingAssertions.TUnit](https://github.com/JohnVerheij/TracingAssertions.TUnit)
- [MetricsAssertions.TUnit](https://github.com/JohnVerheij/MetricsAssertions.TUnit)

## License

[MIT](https://github.com/JohnVerheij/MathAssertions.TUnit/blob/main/LICENSE). Copyright (c) 2026 John Verheij.
