# MathAssertions.TUnit

[![CI](https://github.com/JohnVerheij/MathAssertions.TUnit/actions/workflows/ci.yml/badge.svg)](https://github.com/JohnVerheij/MathAssertions.TUnit/actions/workflows/ci.yml)
[![CodeQL](https://github.com/JohnVerheij/MathAssertions.TUnit/actions/workflows/codeql.yml/badge.svg)](https://github.com/JohnVerheij/MathAssertions.TUnit/actions/workflows/codeql.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/JohnVerheij/MathAssertions.TUnit/badge)](https://scorecard.dev/viewer/?uri=github.com/JohnVerheij/MathAssertions.TUnit)
[![OpenSSF Best Practices](https://www.bestpractices.dev/projects/16140/badge)](https://www.bestpractices.dev/projects/16140)
[![codecov](https://codecov.io/gh/JohnVerheij/MathAssertions.TUnit/branch/main/graph/badge.svg)](https://codecov.io/gh/JohnVerheij/MathAssertions.TUnit)
[![NuGet](https://img.shields.io/nuget/v/MathAssertions.TUnit.svg)](https://www.nuget.org/packages/MathAssertions.TUnit/)
[![Downloads](https://img.shields.io/nuget/dt/MathAssertions.TUnit.svg)](https://www.nuget.org/packages/MathAssertions.TUnit/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512BD4.svg)](https://dotnet.microsoft.com/download/dotnet/10.0)

TUnit-native math assertion library for .NET. Covers tolerance comparisons (scalar, `System.Numerics` compounds, spans, tensors), sequences, statistics, linear algebra, number theory, and 3D geometry. Source-generated entry points integrate with TUnit's `Assert.That(...)` pipeline. The tolerance comparisons handle NaN and infinity explicitly (see [NaN and infinity semantics](#nan-and-infinity-semantics)). AOT-compatible, reflection-free in the assertion path.

> **Scope:** Test projects only. Not intended for production code.

> Part of the **[DotNetAssertions](https://dotnetassertions.dev)** family of assertion extensions for TUnit.

---

## Status

The framework-agnostic core is feature-complete across seven topical clusters and the TUnit adapter exposes a near-full fluent surface over `Assert.That(value).Method(...)`; the documented exception is `ReadOnlyTensorSpan<T>`, which is exposed only at the static `MathTolerance` level (see the carve-out note below the table). v0.2.0 adds rich per-component / per-cell delta rendering to every compound `IsApproximatelyEqualTo` failure message and ships `HasAxisAngleApproximately` for axis-angle-form quaternion rotation checks. Every fluent entry point is generated via TUnit's `[GenerateAssertion]` source generator and integrates directly into the existing `Assert.That(...)` pipeline. v0.3.0 adds the `MathAssertions.Render` namespace with `PoseRenderer`, a pure renderer that turns a position / orientation pose into deterministic, snapshot-friendly text for pinning via `SnapshotAssertions.TUnit`. v0.4.0 adds `IsPoseApproximatelyEqualTo` (and the `Matrix4x4` overload `IsRigidTransformApproximatelyEqualTo`), comparing a pose's position and orientation in one call with separate tolerances and a combined failure diagnostic. v0.5.0 makes the vector parallel check scale-invariant and adds `HasAngleBetweenApproximately` for vectors and `IsRotation` for matrices. v0.7.0 adds tolerance on `(x, y, z)` and `(x, y, z, w)` tuples of `double`, and an `IsNormalized` or `HasMagnitudeApproximately` failure names the length. v0.8.0 adds the first [analyzer](#analyzers), `MATHA001`, whose code fix turns the assertions of a value's components one by one into one assertion on the value.

| Domain | Coverage |
|---|---|
| Tolerance primitives | Scalar / vector / component tuple (v0.7.0+) / quaternion / matrix / plane / complex / span / tensor `IsApproximatelyEqual`; ULP-distance equality; combined relative + absolute tolerance; finiteness, probability, percentage predicates; invertible-transformation roundtrip-identity |
| `System.Numerics` compounds | `Vector2`/`Vector3`/`Vector4` component-wise; `Quaternion` component-wise plus rotational equivalence (SO(3) double-cover); `Matrix4x4` element-wise; `Plane` component-wise plus geometric equivalence; `Complex`; `ReadOnlySpan<double>`/`<float>`; generic `ReadOnlyTensorSpan<T>` |
| Sequences | Monotonicity (strict and non-strict), sortedness, boundedness with NaN-aware element check, arithmetic / geometric progressions, single-step Cauchy convergence, generic length predicates |
| Statistics | Welford's mean + variance, median, percentile (overflow-safe), standard deviation, sum, sigma-bound checks |
| Linear algebra | `Matrix4x4` invariants (symmetric, orthogonal, proper rotation, identity, determinant, trace, invertible); `Vector3` pair properties (orthogonality, scale-invariant parallelism, angle between, linear independence) |
| Number theory | `long` predicates: divisibility, primality (overflow-safe), coprimality, GCD/LCM (`long.MinValue`-aware, `OverflowException`-on-LCM-overflow; `IsDivisibleBy` is `true` for a divisor of `1` or `-1`, including `long.MinValue`), powers of base, perfect square (overflow-safe successor check), modular congruence (canonical-residue form) |
| Geometry3D | Eight primitive `record struct` types (`Sphere`, `AxisAlignedBox`, `OrientedBox`, `Ray3D`, `LineSegment3D`, `Triangle3D`, `Capsule`, `Cylinder`); property predicates (`IsDegenerate`, `IsCollinear`, `AreCoplanar`); containment (point/box/sphere/OBB/convex hull); closest-point distance (point->plane/segment/triangle, citing Ericson, *Real-Time Collision Detection* §§5.1.2, 5.1.5); intersection (sphere-sphere, AABB-AABB, ray-plane/sphere/triangle/AABB, citing Akenine-Möller, Haines, Hoffman, *Real-Time Rendering* 4th ed. §§22.6, 22.7, 22.8); pointcloud aggregates (boundedness, centroid, on-plane, on-sphere) |

`MathAssertions.TUnit` ships ~85 fluent extensions across thirteen adapter classes; `MathAssertions` (the framework-agnostic core) ships the underlying static helpers. See the per-package READMEs and CHANGELOG for the exhaustive method listings.

`ReadOnlyTensorSpan<T>` is exposed only at the static `MathTolerance` level, not as a fluent assertion: TUnit's `[GenerateAssertion]` assertion-builder cannot capture ref-struct values across an `await`. Tensor-fluent integration is candidate work for a later release.

---

## Table of contents

- [Why this package](#why-this-package)
- [Install](#install)
- [Package layout](#package-layout)
- [Namespaces (and a `GlobalUsings.cs` recommendation)](#namespaces-and-a-globalusingscs-recommendation)
- [Quick start](#quick-start)
- [Why component-wise rather than Euclidean distance](#why-component-wise-rather-than-euclidean-distance)
- [Tolerance precision](#tolerance-precision)
- [Entry points](#entry-points)
- [Failure diagnostics](#failure-diagnostics)
- [Analyzers](#analyzers)
- [Cookbook: common patterns](#cookbook-common-patterns)
- [Design notes](#design-notes)
- [NaN and infinity semantics](#nan-and-infinity-semantics)
- [Stability intent (pre-1.0)](#stability-intent-pre-10)
- [Limitations and future work](#limitations-and-future-work)
- [Family compatibility](#family-compatibility)
- [Pair with](#pair-with)
- [Contributing](#contributing)
- [License](#license)

---

## Why this package

Asserting on tolerance-based equality of `System.Numerics` compound types (Vector2/3/4, Quaternion, Matrix4x4, Plane, Complex) typically devolves into one of:

- Manual per-component plumbing in every test:
  ```csharp
  await Assert.That(Math.Abs(actual.X - expected.X)).IsLessThanOrEqualTo(tolerance);
  await Assert.That(Math.Abs(actual.Y - expected.Y)).IsLessThanOrEqualTo(tolerance);
  await Assert.That(Math.Abs(actual.Z - expected.Z)).IsLessThanOrEqualTo(tolerance);
  ```
- A bespoke `Vector3Assertions` class re-implemented in every project, with subtle differences in NaN-handling and infinity-handling between codebases.

This library replaces both with a single fluent DSL that auto-imports alongside TUnit's own assertions. NaN, infinity, and tolerance-validation semantics match TUnit's `IsCloseTo` primitive so the mental model stays consistent.

## Install

```bash
dotnet add package MathAssertions.TUnit
```

**Requirements:** TUnit 1.95.10 or later, .NET 10 or .NET 11. `MathAssertions` (the framework-agnostic core) and TUnit's runtime + assertion deps come transitively. The package is AOT-compatible, trimmable, and uses no runtime reflection in the assertion path.

## Package layout

This repo ships **two** NuGet packages:

| Package | Purpose | Depends on |
|---|---|---|
| [`MathAssertions`](https://www.nuget.org/packages/MathAssertions/) | Framework-agnostic core: `MathTolerance`, `Sequences`, `Statistics`, `LinearAlgebra`, `NumberTheory`, and the `Geometry3D` namespace (~85 static methods plus eight primitive `record struct` types) | BCL + `System.Numerics.Tensors` |
| [`MathAssertions.TUnit`](https://www.nuget.org/packages/MathAssertions.TUnit/) | TUnit-specific fluent entry points generated via `[GenerateAssertion]`: ~85 `Assert.That(value).Method(...)` extensions covering the whole core surface; the [analyzer](#analyzers) `MATHA001` with its code fix (v0.8.0+) | `MathAssertions` + `TUnit.Assertions` + `TUnit.Core` |

You install `MathAssertions.TUnit`; `MathAssertions` comes transitively. Adapters for other test frameworks (NUnit, xUnit, MSTest) are not planned; the family targets TUnit.

## Namespaces (and a `GlobalUsings.cs` recommendation)

The two packages place types in several namespaces with deliberately-different scopes:

| Type / member | Namespace | Auto-imported? |
|---|---|---|
| Source-generated fluent entry points, e.g. `IsApproximatelyEqualTo()` on `Vector3` | `TUnit.Assertions.Extensions` | **Yes** (TUnit auto-imports) |
| Adapter classes (`ScalarAssertions`, `VectorAssertions`, ...) that hold the entry-point source methods | `MathAssertions.TUnit` | **No** (you do not normally name them) |
| `MathTolerance`, `Sequences`, `Statistics`, `LinearAlgebra`, `NumberTheory` (the framework-agnostic helpers) | `MathAssertions` | **No** (needed at the call site only when invoking helpers directly, e.g. from a `[GenerateAssertion]` extension on a private type) |
| `Sphere`, `AxisAlignedBox`, `Ray3D`, `Triangle3D` and the other Geometry3D primitives, plus `Containment`, `Distance`, `Intersection`, `Pointcloud`, `Properties` | `MathAssertions.Geometry3D` | **No** (add `using MathAssertions.Geometry3D;` in files that construct the primitives) |
| `PoseRenderer` | `MathAssertions.Render` | **No** (add `using MathAssertions.Render;` in files that call it) |

The fluent assertions auto-import via `TUnit.Assertions.Extensions`; no extra `using` directive is needed for them if your test project already uses TUnit. The value types and primitives need their own `using` (`System.Numerics` for `Vector3` and friends, `MathAssertions.Geometry3D` for the geometry samples below). For test projects that consume `MathTolerance` directly (as in the [extending to your own types](#cookbook-common-patterns) cookbook entry below), put the namespace into a single `GlobalUsings.cs` so every test file sees it without ceremony:

```csharp
// tests/MyApp.Tests/GlobalUsings.cs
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

That's the canonical use. The fluent extension auto-imports; `using System.Numerics;` is the only additional thing this sample needs beyond standard TUnit usings (the Geometry3D samples also need `using MathAssertions.Geometry3D;`).

---

## Why component-wise rather than Euclidean distance

`IsApproximatelyEqualTo(Vector3, Vector3, tolerance)` compares each component independently:

```text
    Math.Abs((double)a.X - (double)b.X) <= tolerance
 && Math.Abs((double)a.Y - (double)b.Y) <= tolerance
 && Math.Abs((double)a.Z - (double)b.Z) <= tolerance
```

NOT Euclidean distance (`(a - b).Length() <= tolerance`). Reasons:

1. **Easier to reason about per-coordinate error.** A test failing because Z drifted tells you exactly which coordinate misbehaved. A Euclidean-distance test failing tells you "something is off somewhere"; you have to instrument the assertion to find out which axis.
2. **No square-root cost.** Pure component arithmetic, no `Math.Sqrt`. Matters more for matrix-element loops at v0.1.0 (16 elements per Matrix4x4 comparison) than for one Vector3, but the rule applies uniformly.
3. **Matches the most common test-failure mental model.** "Is each component correct" maps onto how production code that produces these vectors typically computes them (per-axis from independent inputs).

If you want Euclidean-distance assertions, compose with TUnit's primitive `IsCloseTo`:

```csharp
await Assert.That((double)Vector3.Distance(a, b)).IsCloseTo(0.0, tolerance);
```

## Tolerance precision

Component values widen to `double` before the per-axis comparison so the caller's `double` tolerance is kept as is and each component difference is computed in `double`. Tight tolerances such as `1e-9` are therefore not lost to `float` rounding.

This precision-preserving cast is locked behavior. Tests pin it; v0.1.0 additive overloads (Vector2, Vector4, Quaternion, Matrix4x4, etc.) inherit it.

---

## Entry points

~85 fluent entry points across thirteen adapter classes cover scalar, `System.Numerics` compounds, `double[]`/`float[]`, sequences, statistics, linear algebra, integer number theory, and a 3D-geometry surface covering property predicates, containment, closest-point distance, ray intersection, and pointcloud aggregates. v0.2.0 adds `HasAxisAngleApproximately` on `Quaternion` and per-component delta rendering in every compound failure message. The exhaustive method listing lives in the [package README](https://github.com/JohnVerheij/MathAssertions.TUnit/blob/main/src/MathAssertions.TUnit/README.md#entry-points); the examples below are representative.

### Vector3 component-wise

| Entry point | Behavior |
|---|---|
| `IsApproximatelyEqualTo(Vector3 expected, double tolerance)` | Asserts every component (`X`, `Y`, `Z`) of the value is within `tolerance` of the corresponding component of `expected`. Components widen to `double` for precision. NaN-aware, infinity-aware (see [NaN and infinity semantics](#nan-and-infinity-semantics)). |

```csharp
var a = new Vector3(1, 2, 3);
var b = new Vector3(1.0001f, 2.0001f, 3.0001f);

await Assert.That(a).IsApproximatelyEqualTo(b, tolerance: 1e-3);
```

### Component tuples (v0.7.0+)

| Entry point | Behavior |
|---|---|
| `IsApproximatelyEqualTo((x, y, z) expected, double tolerance)` / `((x, y, z, w) expected, ...)` | On a tuple of `double`: asserts every component is within `tolerance` of the corresponding component of `expected`, in `double`. For a coordinate carried by a type that is not a `System.Numerics` vector, such as a message with `double` fields, with no projection to a `float` vector. The failure names the components as `X`, `Y`, `Z`, `W`, whatever the tuple's own element names. |

```csharp
MyProtoPosition position = new() { X = 1.0000000001, Y = 2, Z = 3 };

await Assert.That((position.X, position.Y, position.Z)).IsApproximatelyEqualTo((1.0, 2.0, 3.0), tolerance: 1e-9);
```

The actual tuple is all `double`; expected values of type `float`, `int` or `long` convert to `double` (a `long` beyond 2^53 rounds; a `decimal` does not convert), so `(1, 2, 3)` and `(1.5f, 2, 3)` both work, and there is no two-component form. A tuple of `float` components has no fluent overload: put them into a `Vector3` or `Vector4`, which hold them without rounding. In the static `MathTolerance.IsApproximatelyEqual`, a `float`, `int` or `long` tuple converts to the `double` overload, so no value is rounded to `float` (a `long` beyond 2^53 rounds to `double`).

### Quaternion rotational equivalence

```csharp
var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
var negated = new Quaternion(-rotation.X, -rotation.Y, -rotation.Z, -rotation.W);

// q and -q encode the same rotation; component-wise IsApproximatelyEqualTo would fail.
await Assert.That(rotation).IsRotationallyEquivalentTo(negated, tolerance: 1e-6);
```

### Quaternion axis-angle form

```csharp
// "the rotation under test is approximately 90 degrees around the Y axis"
var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

await Assert.That(rotation)
    .HasAxisAngleApproximately(Vector3.UnitY, expectedAngleDegrees: 90.0, tolerance: 1e-4);
```

`HasAxisAngleApproximately` handles the SO(3) double cover and the 180-degree boundary; both `q` and `-q` for the same rotation, as well as `(axis, +180°)` / `(axis, -180°)` / `(-axis, ±180°)`, compare equivalent to the same expected axis-angle pair. Internally compares via the rotational-equivalence dot-product test, then renders the extracted axis / angle in the failure message for diagnosis.

### Pose / rigid-transform approximate equality

A pose is a position and an orientation together. `IsPoseApproximatelyEqualTo` compares both halves in one call, with *separate* tolerances because they carry different units: position as a Euclidean distance, rotation as a geodesic angle in degrees.

```csharp
(Vector3 position, Quaternion orientation) actual = ComputePose(input);

await Assert.That((actual.position, actual.orientation))
    .IsPoseApproximatelyEqualTo((expectedPosition, expectedOrientation),
        positionTolerance: 1e-3, rotationToleranceDegrees: 0.5);

// Matrix4x4 overload: a pose is a rigid transform.
await Assert.That(actualTransform)
    .IsRigidTransformApproximatelyEqualTo(expectedTransform,
        positionTolerance: 1e-3, rotationToleranceDegrees: 0.5);
```

The orientation comparison uses the SO(3) metric, so `q` and `-q` are the same rotation. On failure the combined message renders both poses and the measured position and rotation deltas, flagging which half exceeded its tolerance, so a position-only or orientation-only miss is read at a glance rather than from two independent assertions.

#### Migrating from a per-component quaternion tolerance

`rotationToleranceDegrees` is a **geodesic angle in degrees**, not a per-component delta. If you are replacing a two-call pattern that compared the orientation component-wise with `IsApproximatelyEqualTo(expectedQuaternion, epsilon)`, do **not** reuse that component epsilon as `rotationToleranceDegrees`: the two measure different things. A `1e-6` component epsilon becomes an absurdly tight `1e-6` degrees, while a `0.5` component epsilon becomes a loose half-degree. Pick a fresh value in degrees that matches the angular precision the test actually needs (for example `1e-3` degrees for a near-exact round trip, `0.5` degrees for a solver result). As a rough intuition, for a unit quaternion a small rotation of `θ` radians moves each component by roughly `θ/2`, so a component tolerance `ε` corresponds to an angle near `2ε` radians, or about `115·ε` degrees.

#### Projecting a non-`System.Numerics` pose

`IsPoseApproximatelyEqualTo` operates on `System.Numerics` (`Vector3` position, `Quaternion` orientation). If a pose arrives in another shape, for example a protobuf message with separate `x`/`y`/`z` and `x`/`y`/`z`/`w` fields, project it to `System.Numerics` first and assert on that:

```csharp
static (Vector3 Position, Quaternion Orientation) ToNumerics(ProtoPose p) =>
    (new Vector3((float)p.Position.X, (float)p.Position.Y, (float)p.Position.Z),
     new Quaternion((float)p.Orientation.X, (float)p.Orientation.Y, (float)p.Orientation.Z, (float)p.Orientation.W));

await Assert.That(ToNumerics(actual))
    .IsPoseApproximatelyEqualTo(ToNumerics(expected),
        positionTolerance: 1e-3, rotationToleranceDegrees: 0.5);
```

The cast to `float` loses precision, so distinct `double` positions can become the same `Vector3`: `16777216` and `16777217` both become `16777216f`, and the assertion passes despite a position error of 1. When the `double` precision matters, compare the original `double` fields as a tuple instead *(v0.7.0+)*: `await Assert.That((actual.Position.X, actual.Position.Y, actual.Position.Z)).IsApproximatelyEqualTo((expected.Position.X, expected.Position.Y, expected.Position.Z), 1e-9)`.

### Statistics on a sample

```csharp
double[] sample = [1.0, 2.0, 3.0, 4.0, 5.0];

await Assert.That(sample).HasMeanApproximately(3.0, tolerance: 1e-9);
await Assert.That(sample).HasStdDevApproximately(Math.Sqrt(2.5), tolerance: 1e-9);
await Assert.That(sample).HasPercentileApproximately(50.0, expected: 3.0, tolerance: 1e-9);
```

### 3D-geometry containment / intersection

```csharp
using MathAssertions.Geometry3D;

var sphere = new Sphere(Vector3.Zero, 1f);
await Assert.That(sphere).ContainsPoint(new Vector3(0.3f, 0.3f, 0.3f));

var ray = new Ray3D(new Vector3(-3, 0, 0), Vector3.UnitX);
await Assert.That(ray).IntersectsSphere(sphere);
```

---

## Failure diagnostics

A failed assertion is reported by TUnit as `Expected {expectation}` followed by `but {message}`. The compound `IsApproximatelyEqualTo` assertions have no fixed expectation text of their own, so TUnit uses "to satisfy" plus the method and its arguments as the expectation. The detail comes from the message, which this package builds so the failure can be diagnosed without extra `Console.WriteLine` calls.

For a compound `IsApproximatelyEqualTo` (`Vector2`/`Vector3`/`Vector4`, `Quaternion`, `Plane`, `Complex`, and the `(x, y, z)` / `(x, y, z, w)` tuples) the message contains:

- the expected value and the tolerance;
- the actual value;
- the per-component delta;
- the components that exceeded the tolerance, each with its delta, or with its two values when the delta is not a finite number (`X (NaN vs 1)`: a NaN or infinite component, or a difference past `double.MaxValue`).

The `delta` and `exceeded` values use general (`G`) numeric formatting with `CultureInfo.InvariantCulture`, so the numbers carry full precision (including any float-to-double widening residue) rather than a rounded display form.

Other compound types have their own layouts:

- **`Matrix4x4`:** the actual matrix and the `[row,col]` cells that exceeded the tolerance, each with its delta.
- **`double[]` and `float[]`:** the actual length and either a length mismatch or the first mismatching index with actual, expected, and delta.
- **`IsRotationallyEquivalentTo`:** the actual quaternion, the absolute dot product of the normalized quaternions against its threshold, and both normalized quaternions.
- **`IsGeometricallyEquivalentTo`:** the actual plane and the deltas against both the expected plane and its sign-flipped form.
- **`HasAxisAngleApproximately`:** the actual quaternion, the extracted axis and angle, and the angle delta.
- **`IsPoseApproximatelyEqualTo` and `IsRigidTransformApproximatelyEqualTo`:** both poses, plus the position and rotation deltas, each flagged as within or over its tolerance.
- **`IsNormalized` (`Vector3`, `Quaternion`) and `HasMagnitudeApproximately`** *(v0.7.0+)*: the length, how far it is from the expected one, and the components: `its length was 1.5, which differs from 1 by 0.5 (found <1.5, 0, 0>)`; a length that is not finite reads `its length was NaN, not 1 (found <NaN, 0, 0>)`. The length is computed in `double` from the components, so a `float` component that is not exact shows in full: `1.0011f` has the length `1.001099944114685`.

The exact text format is not stable; see the [Stability intent](#stability-intent-pre-10) section.

---

## Analyzers

The MathAssertions.TUnit package ships an analyzer for test code with one rule and its code fix *(v0.8.0+)*. The core package `MathAssertions` has no analyzer: the rule is about the TUnit assertions. The rule is information by default: the IDE shows it as a suggestion with the fix, it does not appear in build output, and it does not fail a build that treats warnings as errors. `AnalysisMode=All` does not change that (it sets the severities of the .NET analyzers' own rules). A blanket `dotnet_analyzer_diagnostic.severity = warning` in `.editorconfig` does: it applies to every analyzer rule that is enabled by default, as `MATHA001` is, and has no more specific severity entry, so the rule becomes a warning and `TreatWarningsAsErrors` fails on it. An entry for the rule (`dotnet_diagnostic.MATHA001.severity`) or for its category (`dotnet_analyzer_diagnostic.category-MathAssertions.severity`) takes precedence over the blanket one, so this entry keeps the rule informational in that setup:

```ini
dotnet_diagnostic.MATHA001.severity = suggestion
```

| Rule | Severity | Reports | Code fix |
|---|---|---|---|
| [`MATHA001`](#matha001) | Info | The components of one value asserted one by one | One `IsApproximatelyEqualTo` on the value |

The package is for test projects only, so the rule reads every file of a project that references it; generated code is left out. The diagnostic links to its section below.

### MATHA001

**Components of one value asserted one by one** (Info). Reports two or more consecutive statements of one block that each assert one component of the same value within the same tolerance, when together they assert every component of the value's type. Separate assertions stop at the first component that is out of tolerance; one assertion on the value checks every component and its failure lists the delta of each (see [Failure diagnostics](#failure-diagnostics)).

```csharp
// Reported: the first component out of tolerance hides the others.
await Assert.That(actual.X).IsEqualTo(target.X).Within(tolerance);
await Assert.That(actual.Y).IsEqualTo(target.Y).Within(tolerance);
await Assert.That(actual.Z).IsApproximatelyEqualTo(target.Z, tolerance);
```

The code fix replaces the statements with one:

```csharp
await Assert.That(actual).IsApproximatelyEqualTo(new Vector3(target.X, target.Y, target.Z), tolerance);
```

When the expected values are the components of one value, as here, pass that value instead: `IsApproximatelyEqualTo(target, tolerance)`.

What the rule matches:

- each statement is `await Assert.That(R.C).IsEqualTo(e).Within(t);` (TUnit's absolute tolerance) or `await Assert.That(R.C).IsApproximatelyEqualTo(e, t);` (the scalar `float` and `double` forms of this package), also with named arguments, explicit type arguments on `Assert.That`, a qualified `Assert`, or `That` under `using static TUnit.Assertions.Assert;`, and as a static call of `IsEqualTo` or `IsApproximatelyEqualTo` that passes the source first (`ScalarAssertions.IsApproximatelyEqualTo(Assert.That(v.X), 1f, tolerance)`). A static call that passes the expected value or the tolerance before the source, by name (`IsApproximatelyEqualTo(tolerance: t, source: Assert.That(v.X), expected: e)`), is left alone: C# evaluates arguments in the order they are written, so it evaluates them before it reads `R.C`, where the single assertion reads `R` first;
- `R` is the same expression in every statement, compared as written, and free of side effects: a local, a parameter, `this`, or a chain of fields and properties without arguments (`pose.Position`, `Pose.Origin.Position`, `nullable.Value`). A call or an indexer is not (`Make().X`, `points[0].X`). Property getters, the components' included, count as free of side effects, as the .NET design guidelines require, and as not throwing, as they ask too: the tuple form reads every component before it checks any. That takes in a getter whose value changes by itself (`DateTime.Now`, `Stopwatch.Elapsed`): in a later statement's expected value, the single assertion reads it once, and earlier than that statement would. A static member counts as well; the static constructor that reading it can run is taken to be free of side effects and not to throw;
- `t` is the same expression in every statement, compared as written: a constant (`1e-3f`, `2 * Tolerance`) or free of side effects, that is an expression of the kind `R` is (`tolerance`, `Settings.Tolerance`), or a built-in operator, a conversion other than a user-defined one, or a method of `Math` or `MathF` that takes every argument by value, on constants and such expressions (`2 * tolerance`, `(float)tolerance`, `MathF.Abs(tolerance)`), so one evaluation instead of several changes nothing. A user-defined operator or conversion is a call, and a conversion from `dynamic` can call one, so a tolerance that contains one is not free of side effects. The tolerance may throw (`Math.Clamp(tolerance, low, high)`): the first statement evaluates it before any check, as the single assertion does. For `float` components it is not an integer that the conversion to `float` can round: the statements take the tolerance as a `float` and the single assertion takes it as a `double`, so a tolerance of `16777217` would be `16777216` in the statements only. An integer constant that `float` holds (`1`), an integer of at most 16 bits (`short`, `byte`) and an integer cast to `float` in the statement (`(float)count`) are fine;
- each expected value `e` is a constant or free of side effects in the same way (`target.X`, `start.X + 1f`, `MathF.Cos(angle)`), because the single assertion reads `R` before it evaluates the expected values, evaluates them in the order `X`, `Y`, `Z`, `W`, and evaluates `t` after them;
- each expected value but the first statement's also cannot throw (see the list below), because the single assertion evaluates every expected value before it checks any component, where the separate statements evaluate an expected value only after every statement before it passed. An exception from it would take the place of the failure of an earlier statement, and a `catch` around the statements would then turn a failing test into a passing one. The first statement evaluates its expected value before any check, as the single assertion does, so that one may throw (`IsEqualTo(1 / divisor)` in the first statement is reported), unless the statement passes a tolerance that can throw too, by name and before it (`IsApproximatelyEqualTo(tolerance: Math.Clamp(t, low, high), expected: 1 / divisor)`): C# evaluates arguments in the order they are written, and the single assertion evaluates the tolerance after the expected values;
- each `C` is a different component, in any order, and together they are every component of the type of `R`:

| Type of `R` | Components | The single assertion of the fix |
|---|---|---|
| `Vector2` | `X`, `Y` | `await Assert.That(R).IsApproximatelyEqualTo(new Vector2(eX, eY), t);` |
| `Vector3` | `X`, `Y`, `Z` | `await Assert.That(R).IsApproximatelyEqualTo(new Vector3(eX, eY, eZ), t);` |
| `Vector4`, `Quaternion` | `X`, `Y`, `Z`, `W` | `await Assert.That(R).IsApproximatelyEqualTo(new Vector4(eX, eY, eZ, eW), t);` (`new Quaternion(...)` for a quaternion) |
| Any other type whose `X`, `Y` and `Z` are `double` instance fields or properties, with no `W` | `X`, `Y`, `Z` | `await Assert.That((R.X, R.Y, R.Z)).IsApproximatelyEqualTo((eX, eY, eZ), t);` |
| The same, with a `double` `W` | `X`, `Y`, `Z`, `W` | `await Assert.That((R.X, R.Y, R.Z, R.W)).IsApproximatelyEqualTo((eX, eY, eZ, eW), t);` |

An expected value cannot throw when every part of it is one of these:

- a constant;
- a read free of side effects, as `R` is (a local, a parameter, `this`, or a chain of fields and properties without arguments, from one of these or from a static member), in which every member read on a value is read on `this`, on a value type (`target.X` of a `Vector3`), or on another value, such as a reference or a `Nullable<T>`, that the compiler's nullable analysis knows is not `null` before the statements: declared non-nullable (`pose.Position.X` of a `Pose pose`), checked before them (`maybe.Value.X` after `if (maybe.HasValue)`), or marked with `!`. A dereference in one of the statements does not count, although nullable analysis learns from it for the statements after it: the single assertion may evaluate the later read before it. A reference declared without nullable annotations (where they are off, as under `#nullable disable annotations` or `<Nullable>warnings</Nullable>`, or in an assembly built without them) is oblivious: nullable analysis takes it to be not `null` without knowing it, so a read through it counts as one that can throw, as does a read through a reference or a `Nullable<T>` where nullable analysis is off, as under `#nullable disable`. The rule takes the flow state of nullable analysis as given, and the analysis does not track everything: a value from an API without annotations stored in an annotated local (`var child = legacy.Child;`), a local set to `null` after a lambda that reads it is created, and a field that a call sets to `null` after a check all count as known not `null`. Property getters and static constructors are taken not to throw, as the .NET design guidelines ask of them, in the same way property getters are taken to be free of side effects;
- a built-in operator on `float` or `double` values, which gives infinity or NaN instead of throwing (`1f / zero`);
- a built-in operator on integers, but not `/` or `%` (`DivideByZeroException` for a zero divisor, `OverflowException` for `int.MinValue / -1`), nor `+`, `-`, `*` or unary `-` in a `checked` context (`OverflowException`);
- an implicit numeric conversion (`int` to `float`), an explicit numeric conversion to `float` or `double` (`(float)d`, also from `decimal`), an explicit numeric conversion outside a `checked` context that neither starts nor ends at `decimal` (`(int)d`), or a cast to the same type;
- a call of one of these methods of `Math` or `MathF`, in an overload whose parameters are all `float` or `double`, which return NaN or an infinity instead of throwing: `Abs`, `Acos`, `Acosh`, `Asin`, `Asinh`, `Atan`, `Atan2`, `Atanh`, `BitDecrement`, `BitIncrement`, `Cbrt`, `Ceiling`, `CopySign`, `Cos`, `Cosh`, `Exp`, `Floor`, `FusedMultiplyAdd`, `IEEERemainder`, `ILogB`, `Log`, `Log10`, `Log2`, `Max`, `MaxMagnitude`, `Min`, `MinMagnitude`, `Pow`, `ReciprocalEstimate`, `ReciprocalSqrtEstimate`, `Round`, `Sin`, `Sinh`, `Sqrt`, `Tan`, `Tanh` and `Truncate`.

Anything else counts as able to throw: an operator on `decimal` (its arithmetic throws `OverflowException`), a `checked` cast to an integer type, an explicit conversion from `float` or `double` to `decimal`, or from `decimal` to another type than `float` or `double`, a cast from a `Nullable<T>` to its value type, an unboxing, `Math.Clamp` (`ArgumentException` when `min > max`), `Sign` of a `float` or `double` (`ArithmeticException` for NaN), `Round` with digits or a `MidpointRounding`, and any overload with a parameter of another type, such as `Math.Abs(int)` (`OverflowException` for `int.MinValue`) or `Math.Max(int, int)`.

The fix writes the expected values in the order `X`, `Y`, `Z`, `W` (each is free of side effects, so their order changes nothing), and the tolerance as written, with a `checked` or `unchecked` around them. It names the type as the file can see it (`Vector3` under `using System.Numerics;`, `System.Numerics.Vector3` without it), writes `Assert.That` and `R` on one line, and keeps a comment before the first statement and one after the last; a statement with a comment or a directive inside it is not reported, so the fix drops none. *Fix all* replaces every group of a document, project or solution at once.

The fix checks the same tolerance per component, except in the edge cases below, where the single assertion is stricter than the statements written with `Within`. Both compare each component with an absolute tolerance, `|actual - expected| <= tolerance`, where NaN matches NaN and an infinity matches the same infinity. The edge cases:

- for `float` components, `Within` subtracts in `float`, and the rounding can bring a difference just over the tolerance down onto it; this package subtracts in `double`, where the difference is not rounded to `float`, so such a difference now fails;
- a negative or NaN tolerance throws `ArgumentOutOfRangeException` where `Within` compared against it;
- an infinite tolerance no longer matches an infinity with a finite value or with the opposite infinity, for `float` and `double` components: with `Within`, the difference of either pair is infinite and so within an infinite tolerance.

Statements written with the scalar `IsApproximatelyEqualTo` already compare as the single assertion does.

Left alone:

- a partial group, such as only `X` and `Y` of a `Vector3`: no single assertion says "only X and Y";
- statements on different receivers or with different tolerances, and a group with another statement between its statements (a declaration, a call, an `await` of anything else, a nested block);
- a comment or a preprocessor directive between two of the statements or inside one of them (`IsEqualTo(1f /* nominal */)`), and a label passed explicitly (`Assert.That(v.X, "x axis")`, or the expression text of `IsEqualTo` or `IsApproximatelyEqualTo`), which the fix would drop;
- an expected value that is not a constant or free of side effects in the way above, in any statement: one with side effects (`IsEqualTo(queue.Dequeue())`, `IsEqualTo(await GetAsync())`, `IsEqualTo(Compute(pose))`) could change a component that a later statement reads (`IsEqualTo((v.Y = 1f) - 1f)` sets `v.Y`) while the single assertion reads `R` first, and the fix would evaluate it in another order and before the checks of the statements before it; and the rule does not look into other expressions (`flag ? a : b`, `x ?? 0f`, `points[0].X`);
- an expected value that can throw after the first statement (`IsEqualTo(1 / divisor)`, `IsEqualTo(Math.Clamp(x, low, high))`, `IsEqualTo(maybe.Value.Y)` without a check of `maybe.HasValue` before the statements): the single assertion would throw it before it checks the components that the statements before it check; and one that can throw in the first statement when that statement passes a tolerance that can throw too, by name and before it;
- a static call of `IsEqualTo` or `IsApproximatelyEqualTo` that passes the expected value or the tolerance before the source, by name, as it evaluates them before it reads `R.C`;
- for `float` components, a tolerance that is an `int`, `uint`, `long`, `ulong`, `nint` or `nuint` other than a constant that `float` holds, as the statements may round it and the single assertion does not;
- a statement that casts the result of `Assert.That` with a cast that can throw (`((IMySource)(object)Assert.That(v.X)).IsApproximatelyEqualTo(1f, t)`), which the fix would drop;
- a statement with a syntax error, such as a missing `;` while the code is typed;
- a type with `float` components other than the `System.Numerics` ones, a type with only `X` and `Y` as `double` (there is no two-component tuple form), and one whose `W` is not a `double`;
- a group whose single assertion would call another `IsApproximatelyEqualTo`, such as one the project declares for `Vector3` in an enclosing namespace, which C# picks before this package's, or another `That`, such as one for `Vector2` in a second class under `using static`: the fix would check something else, or nothing;
- a group that may be in a scope of TUnit's `Assert.Multiple()`, where each assertion reports its own failure, the form [Pattern: assert each axis individually with `Assert.Multiple`](#pattern-assert-each-axis-individually-with-assertmultiple) offers for a separate check per axis: the body of a `using` statement, or the statements after a `using` declaration in the same block or an enclosing one, whose resource calls `Assert.Multiple()` or has the type it returns, `IDisposable`. So `using (Assert.Multiple())`, `using var scope = Assert.Multiple();`, a scope held in a variable (`using (scope)`) and one a helper returns as `IDisposable` all count. The analyzer cannot tell such a scope from another resource typed `IDisposable` (`logger.BeginScope(...)`), so a group under any of them is left alone too. A scope disposed by calling `Dispose()`, in a `finally` block for instance, does not count.

Not in this rule: `IsRotationallyEquivalentTo` instead of a component-wise quaternion comparison. Whether `q` and `-q` should match is the test's intent, which the analyzer cannot see (see [Pattern: comparing quaternions](#pattern-comparing-quaternions)).

### Configuring the rule

The severity goes in an `.editorconfig`, as for any analyzer. A section path with a folder in it is relative to the folder of the `.editorconfig` file, so the path below belongs in the `.editorconfig` at the repository root:

```ini
# The root .editorconfig: every test project asserts a value in one statement.
[tests/**.cs]
dotnet_diagnostic.MATHA001.severity = warning
```

In an `.editorconfig` in a test project's own folder, `[*.cs]` covers that project. `none` turns the rule off.

---

## Cookbook: common patterns

### Pattern: assert a computed Vector3 against a target

```csharp
[Test]
public async Task ComputedPositionIsApproximatelyAtTarget(CancellationToken ct)
{
    Vector3 target = new(0.300f, 0.150f, 0.450f);
    Vector3 actual = SolveTrajectory(input);

    await Assert.That(actual).IsApproximatelyEqualTo(target, tolerance: 1e-3);
}
```

### Pattern: pin a pose as a snapshot

`IsApproximatelyEqualTo` checks one numeric value against a literal expected within tolerance. To pin a *whole pose* (position and orientation together) as a snapshot baseline, render it to deterministic text with `MathAssertions.Render.PoseRenderer` and pin the result. A regression that flips a quaternion sign or swaps two pose fields then surfaces as a snapshot diff, even when each component still passes its own tolerance check.

```csharp no-compile
using System.Numerics;
using MathAssertions.Render;

[Test]
public async Task PoseMatchesBaseline(CancellationToken ct)
{
    (Vector3 position, Quaternion orientation) = ComputePose(input);

    var rendered = PoseRenderer.Render(position, orientation, tolerance: 1e-4);
    await Assert.That(rendered).MatchesSnapshot();
}
```

`PoseRenderer` lives in the framework-agnostic `MathAssertions` core and takes no dependency on a snapshot framework; `MatchesSnapshot()` is from the sibling [`SnapshotAssertions.TUnit`](https://www.nuget.org/packages/SnapshotAssertions.TUnit/) package. The two-line composition is deliberate: the renderer never hard-depends on a snapshot framework. The quaternion is rendered verbatim (the sign is not canonicalized), so a `q` / `-q` flip is caught; the tolerance is recorded into the output, so a tolerance silently loosened during a refactor also shows up as a diff. The `Render(position, tolerance)` and `Render(orientation, tolerance)` overloads pin the position or orientation alone.

Only `PoseRenderer` lives in `MathAssertions.Render`. The assertions, the quaternion ones included, auto-import with `Assert.That`, so `using MathAssertions.Render;` is needed only in files that call `PoseRenderer`.

### Pattern: assert a pose whose orientation comes from a protobuf message

The pose assertions take `System.Numerics` types (`Vector3` and `Quaternion`). A pose delivered over the wire as a protobuf message usually carries its own position and orientation message types with `double` (or `float`) fields. Project the protobuf pose to `System.Numerics` first, then assert. Keeping the projection in one small mapping helper (here `ToVector3()` / `ToQuaternion()`) means the assertion reads the same whether the pose came from a solver or a deserialized message.

```csharp
using System.Numerics;

// MyProtoPose is your generated protobuf message; ToVector3() / ToQuaternion()
// are your own one-line projections from its fields onto System.Numerics types.
private static Vector3 ToVector3(MyProtoPosition p) => new((float)p.X, (float)p.Y, (float)p.Z);
private static Quaternion ToQuaternion(MyProtoOrientation q) => new((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);

[Test]
public async Task DecodedPoseMatchesExpected(CancellationToken ct)
{
    MyProtoPose decoded = MyProtoPose.Parser.ParseFrom(payload);

    await Assert.That((ToVector3(decoded.Position), ToQuaternion(decoded.Orientation)))
        .IsPoseApproximatelyEqualTo(
            (expectedPosition, expectedOrientation),
            positionTolerance: 1e-3,
            rotationToleranceDegrees: 0.5);
}
```

A protobuf orientation is rarely a unit quaternion to the bit, and a default-initialized message leaves it as `(0, 0, 0, 0)`. Both are handled: the orientation comparison normalizes before measuring the geodesic angle, and a non-normalizable `(0, 0, 0, 0)` falls back to a componentwise comparison, so a default-pose round-trip passes while a real mismatch still fails. The `float` casts lose precision for `double` fields; see [Projecting a non-`System.Numerics` pose](#projecting-a-non-systemnumerics-pose).

### Pattern: extend the same DSL to your own domain types

The `IsApproximatelyEqualTo` DSL works on any consumer-defined type via a one-line `[GenerateAssertion]` extension that calls `MathTolerance.IsApproximatelyEqual` on each component you care about. Your domain types stay in your own code; the package never sees them.

```csharp
using MathAssertions;
using TUnit.Assertions.Attributes;

// In your test project, anywhere with a [GenerateAssertion]-eligible static class:
file static class PositionAssertions
{
    [GenerateAssertion(
        ExpectationMessage = "to be approximately equal to {expected} within tolerance {tolerance}",
        InlineMethodBody = true)]
    public static bool IsApproximatelyEqualTo(this MyPosition value, MyPosition expected, double tolerance)
        => MathTolerance.IsApproximatelyEqual(value.AsVector3(), expected.AsVector3(), tolerance);
}

// Now in tests:
await Assert.That(actualPosition).IsApproximatelyEqualTo(expectedPosition, tolerance: 1e-6);
```

This is the design center of the package: consumers do not have to wait for upstream support of their types; they get a fluent DSL on whatever types they have, in five lines.

### Pattern: assert each axis individually with `Assert.Multiple`

When per-axis diagnostics matter more than the package's failure-message format, fall back to the primitive:

```csharp
using (Assert.Multiple())
{
    await Assert.That((double)actual.X).IsCloseTo(target.X, 1e-3);
    await Assert.That((double)actual.Y).IsCloseTo(target.Y, 1e-3);
    await Assert.That((double)actual.Z).IsCloseTo(target.Z, 1e-3);
}
```

Each axis reports as its own assertion. A single `IsApproximatelyEqualTo` call already names every component that exceeded the tolerance, with its delta (v0.2.0+, see [Failure diagnostics](#failure-diagnostics)); use the per-axis form when each axis should be a separate, individually named check. [`MATHA001`](#matha001) leaves per-axis assertions in an `Assert.Multiple()` scope alone when a `using` statement or declaration disposes the scope, written there, held in a variable or returned by a helper.

### Pattern: comparing quaternions

`IsApproximatelyEqualTo` is component-wise. Two unit quaternions `q` and `-q` represent the same physical rotation (the SO(3) double-cover) but fail component-wise comparison. If the production code may emit either sign of a unit quaternion (calibration outputs, slerp interpolation, normalization that picks a sign), use `IsRotationallyEquivalentTo`:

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

Use `IsApproximatelyEqualTo` when component identity matters (serialization roundtrips, exact storage formats). Use `IsRotationallyEquivalentTo` when geometric meaning matters (physical orientations, rotations applied to vectors). The implementation normalizes both inputs internally, so non-unit operands produce the correct rotational verdict.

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

When a transformation is invertible (`f` and its inverse `g`, where `g(f(x)) == x` within tolerance), `MathTolerance.HasRoundtripIdentity(double input, Func<double,double> forward, Func<double,double> backward, double tolerance)` checks the round-trip in one call. The primitive is `double`-only on purpose; consumers compose their own predicate for other types.

Three worked examples:

```csharp
// 1. Sin and Asin compose back to the input within tolerance.
await Assert.That(MathTolerance.HasRoundtripIdentity(
    0.42, Math.Sin, Math.Asin, tolerance: 1e-12)).IsTrue();

// 2. Degree / radian conversion.
await Assert.That(MathTolerance.HasRoundtripIdentity(
    45.0,
    d => d * Math.PI / 180.0,
    r => r * 180.0 / Math.PI,
    tolerance: 1e-12)).IsTrue();

// 3. Encode / decode, with consumer-supplied delegates wrapping the under-test API.
//    Useful for serializer roundtrips when the encode / decode operate on a numeric
//    representation (e.g. epoch milliseconds <-> DateTimeOffset). Both halves of the
//    encode/decode round-trip are embedded inside the `forward` delegate; the `inverse`
//    delegate is the identity cast that re-widens the long result back to the double
//    the primitive operates on.
await Assert.That(MathTolerance.HasRoundtripIdentity(
    epochMs,
    forward: ms => DateTimeOffset.FromUnixTimeMilliseconds((long)ms).ToUnixTimeMilliseconds(),
    inverse: ms => (double)ms,  // identity widen; the encode/decode round-trip is in `forward`
    tolerance: 0.5)).IsTrue();
```

When the round-trip needs typed inputs (vector / quaternion / serializer pair), compose `[GenerateAssertion]` on your own type rather than chaining `HasRoundtripIdentity`: the primitive is intentionally `double`-only so the family does not lock in a particular cross-type roundtrip surface.

### Pattern: comparing angles that wrap at 360 degrees

A yaw, heading or any angle in degrees repeats every 360 degrees, so the plain difference of `179.9` and `-179.9` (359.8) says nothing about how far apart they are. `IsAngleApproximatelyEqualTo` compares on the circle: the distance is the shorter arc, in `[0, 180]`, so `359` and `1` are 2 degrees apart and `+180` equals `-180`. It exists for `double` and `float`, and the tolerance is in degrees.

```csharp
// +180 and -180 are the same direction; 179.99 is within 0.05 degrees of it:
await Assert.That(yawDegrees).IsAngleApproximatelyEqualTo(-180f, toleranceDegrees: 0.05f);

// The wrapped difference as a number, and the same check as a plain boolean, for a loop that collects mismatches:
float difference = MathTolerance.AngleDifferenceDegrees(yawDegrees, expectedYawDegrees);
bool matches = MathTolerance.IsAngleApproximatelyEqual(yawDegrees, expectedYawDegrees, 0.05f);
```

A failure shows the wrapped difference:

```text
Expected to satisfy IsAngleApproximatelyEqualTo(170, 10)
but the wrapped difference is 20 degrees, outside the tolerance of 10 degrees
  actual:   -170 degrees
  expected: 170 degrees (angles compared modulo 360)
```

A NaN or infinite angle never matches (not even NaN against NaN): it has no position on the circle. Huge angles are reduced modulo 360 exactly, so `1e7` degrees keeps its precision. Use `IsApproximatelyEqualTo` when the plain difference is what you mean, and `HasAxisAngleApproximately` or `IsRotationallyEquivalentTo` for rotations given as quaternions.

### Pattern: geometric checks on vectors and rotations (v0.5.0+)

```csharp
// The unsigned angle between two directions, in radians (0..pi):
await Assert.That(forward).HasAngleBetweenApproximately(target, expectedRadians: Math.PI / 2, tolerance: 1e-6);

// Parallel or antiparallel, whatever the lengths: both lengths must be above the tolerance (a
// shorter vector counts as parallel to anything). The lengths and the cross product are computed
// in double, so no float vector can overflow them.
// The tolerance is the sine of the allowed deviation, so 1e-3 admits about a milliradian.
await Assert.That(axis).IsParallelTo(new Vector3(0, 0, 10), tolerance: 1e-3);

// A unit vector, and a unit quaternion:
await Assert.That(Vector3.Normalize(direction)).IsNormalized(tolerance: 1e-6);
await Assert.That(orientation).IsNormalized(tolerance: 1e-6);

// A proper rotation: three checks that must all pass, each within the tolerance: M * M^T = I, the last
// column is 0, 0, 0, 1 (the affine form), and the determinant is +1. A reflection (determinant -1)
// fails under any tolerance below 2. A matrix with a translation or a scale factor other than +1 or -1
// fails unless the checks stay within the tolerance. CreateScale(-1, -1, 1) is a 180-degree rotation
// about Z and passes. A 4D rotation that mixes W with X, Y or Z fails the last-column check, where
// IsOrthogonal, a pure 4x4 check, accepts it.
await Assert.That(Matrix4x4.CreateFromQuaternion(orientation)).IsRotation(tolerance: 1e-5);
```

For two quaternions that should describe the same rotation, see [comparing quaternions](#pattern-comparing-quaternions): `IsRotationallyEquivalentTo` accepts both signs of the double cover.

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

This reads as "the quaternion is approximately the zero quaternion" and fails for any rotation including the identity rotation `Quaternion.Identity` (which has `W = 1`). No specialized `IsZeroQuaternion` extension is needed; the BCL constant plus the existing component-wise comparison cover the case.

---

## Design notes

- **`IsApproximatelyEqualTo`, not `IsCloseTo`.** TUnit core's `IsCloseTo` is for scalar `double` / `float`; reusing the name on compound types would imply the same scalar-distance semantics and cause bugs. `IsApproximatelyEqualTo` names the compound, component-wise, NaN/infinity-aware comparison. `ScalarAssertions` does provide a scalar `IsApproximatelyEqualTo` for `double` and `float` that follows the same NaN and infinity rules; TUnit's own `IsCloseTo` remains the idiom for scalar distance checks. The core `MathTolerance.IsApproximatelyEqual(double, double, double)` is available to `[GenerateAssertion]` authors.
- **Components widen to `double`; tolerance is not narrowed to `float`.** A `double` tolerance is kept at full precision and the component difference is computed in `double`, so tight tolerances are not lost to `float` rounding. See [Tolerance precision](#tolerance-precision).
- **The analyzer ships inside the adapter package.** `MathAssertions.Analyzers.dll` and its code fix, `MathAssertions.CodeFixes.dll`, are in the MathAssertions.TUnit package under `analyzers/dotnet/cs`, versioned with the assertions they guard; the core package has none, as the rule is about the TUnit assertions. Both are built against Roslyn 4.12, below the compiler of the oldest supported SDK, so every compiler and IDE in use loads them. The code fix lives apart from the analyzer because it needs the Roslyn workspace, which the compiler does not load.

## NaN and infinity semantics

Match TUnit's `IsCloseTo` primitive semantics:

| Both | Comparison | Result |
|---|---|---|
| NaN | NaN | `true` (under any valid tolerance) |
| One NaN, other not | (anything) | `false` |
| Same-sign infinity | (anything) | `true` |
| Opposite-sign infinity | (anything) | `false` |
| Finite | `Math.Abs(a - b) <= tolerance` | as expected |
| Tolerance is NaN or negative | (anything) | `ArgumentOutOfRangeException` at call time |

For the Vector3 overload, every component pair is evaluated against this table; the assertion passes iff all three pairs pass.

The generic `ReadOnlyTensorSpan<T>` overload follows the same rows, infinities included, under every tolerance (positive infinity as well). For integer element types a difference beyond the range of the type (for example `int.MaxValue` against `int.MinValue`) is larger than any tolerance and compares unequal; unsigned types do not wrap.

This table describes the tolerance comparisons. The checks that test a bound fail on NaN instead of passing: the pose position comparison (a NaN distance, from a NaN coordinate or infinite coordinates that cancel, never matches, not even NaN against NaN), the pointcloud on-plane and on-sphere checks, convex-hull containment (a NaN point or vertex), the four monotonic-sequence checks (any NaN in the span), the collinear and coplanar checks (a point with a NaN or infinite coordinate), and ray-box intersection. The angle comparison never matches a NaN or infinite angle. A quaternion that cannot be normalized (the zero quaternion) is compared componentwise at a fixed tolerance of `1e-6` by `IsRotationallyEquivalentTo`, `HasAxisAngleApproximately` and the pose comparison: it matches itself and no real rotation. A quaternion with a NaN or infinite component never matches in those three, not even itself. `AreLinearlyIndependent` returns `false` for a vector with a NaN or infinite component, and the two progression checks (`IsArithmeticProgression`, `IsGeometricProgression`) return `false` for a sequence that contains a NaN or an infinity (a NaN difference or ratio would otherwise equal itself). The convergence checks (`IsCauchyConvergent`, `ConvergesTo`) and `IsApproximatelyEqualTo` on a quaternion with NaN components follow the table above, where NaN against NaN is equal.

### Statistics: NaN and tolerance units

Every `Statistics` method states what it does with a NaN in the sample and what unit its tolerance has. No method ignores NaN; filter the sample first when NaN is expected.

| Method | Tolerance unit | A NaN in the sample |
|---|---|---|
| `MeanAndVariance` | (returns the pair) | Mean and variance are NaN. An empty sample gives `(NaN, NaN)`, a single value `(value, 0)` (a single NaN included). |
| `HasMeanApproximately` | the unit of the values | The mean is NaN: it matches only an expected NaN. An empty sample returns `false`. |
| `HasVarianceApproximately` | the squared unit of the values | The variance is NaN: it matches only an expected NaN. Fewer than two values return `false`. |
| `HasStdDevApproximately` | the unit of the values | The deviation is NaN: it matches only an expected NaN. Fewer than two values return `false`. |
| `HasSumApproximately` | the unit of the values | The sum is NaN: it matches only an expected NaN. An empty sample sums to `0`. |
| `HasMedianApproximately` | the unit of the values | NaN sorts first; the median is NaN only when a NaN lands on a middle position. An empty sample returns `false`. |
| `HasPercentileApproximately` | the unit of the values | NaN sorts first; the result is NaN only for the ranks that interpolate it. The percentile is on the scale 0 to 100 (50 is the median). An empty sample returns `false`. |
| `IsWithinSigmasOfMean` | standard deviations (a multiple, no unit) | A NaN value or a NaN in the sample returns `false`. Fewer than two values return `false`. |
| `AreAllWithinSigmasOfMean` | standard deviations (a multiple, no unit) | A NaN in the sample returns `false`. Fewer than two values return `false`. |

An infinite `sigmas` over a sample whose standard deviation is zero gives a NaN envelope (`infinity * 0`), which nothing is within.

A sample of finite values is summarized without overflow or underflow, whatever its magnitudes. The mean and the sum are exact, rounded once to the nearest `double`, in any order: the mean of `[double.MaxValue, -double.MaxValue]` is `0`, `[1e300, 1e200, 1, -1e200, -1e300]` sums to `1`, and a sum is infinite only when the total does not fit in a `double`, not when a running partial sum overflowed on the way. Values only a few units in the last place apart keep their variance, and the standard deviation of `[1e200, 3e200]` is `1.41e200` although its variance (`2e400`) is infinite. The sigma checks keep their envelope as a mantissa and a power of two, so they hold for any magnitudes, also when the standard deviation does not fit in a `double`.


## Stability intent (pre-1.0)

This is a 0.x release and the public API may evolve. Specifically:

- **Additive changes** (new entry points, new tolerance overloads, additional `System.Numerics` types) ship in any patch without breaking ApiCompat. Entry points present in a prior version remain present, with compatible signatures, in every subsequent release that targets the same TFM.
- **Breaking changes** to existing signatures bump the minor version (0.X.0) and are called out in the [CHANGELOG](CHANGELOG.md). v0.2.0 evolved the source-method return types of the compound `IsApproximatelyEqualTo` family from `bool` to `AssertionResult` to enable rich per-component failure messages, and v0.7.0 those of `IsNormalized` (`Vector3`, `Quaternion`) and `HasMagnitudeApproximately`, so a failure names the length; the generated TUnit chain extensions (`Assert.That(value).IsApproximatelyEqualTo(...)`) are unaffected at the chain-syntax level.
- **Analyzer rules** keep their IDs. A new rule ships as information unless it reports code that is wrong wherever it appears, and a rule's default severity rises only in a minor release, named in the [CHANGELOG](CHANGELOG.md).
- **`PackageValidationBaselineVersion`** pins to the previous shipped version, so ApiCompat breakage is caught at pack time. Strict-mode baseline validation captures additive changes and intentional API evolution as accepted entries in `CompatibilitySuppressions.xml`.

The 1.0 milestone signals API stability; see [Limitations and future work](#limitations-and-future-work) for what's still being designed.

## Limitations and future work

The catalog covers System.Numerics compounds (vectors, quaternions, matrices, planes, complex), span/tensor and array overloads, statistics, linear-algebra invariants, number theory, and Geometry3D primitives with containment, intersection, and point-distance. Everything below is demand-driven; nothing is committed.

- **Depth:** more Geometry3D (OrientedBox SAT, triangle-triangle, Hausdorff, RANSAC), statistics (distributions, correlation), mesh validity, `BigInteger` number theory.
- **`ReadOnlyTensorSpan<T>` fluent adapter:** the static `MathTolerance` overload exists; the fluent form is blocked on TUnit capturing ref-struct values across `await`.
- **Sibling adapters** (`MathAssertions.MathNet.TUnit`, `MathAssertions.GeometRi.TUnit`, and similar): separate packages, built on request.

Out of scope: statistical inference / hypothesis testing, symbolic math, 2D-Euclidean primitives in core (2D would arrive via an adapter), and production-code use.

## Family compatibility

The nine assertion-family packages: `LogAssertions.TUnit`, `TimeAssertions.TUnit`, `SnapshotAssertions.TUnit`, `MathAssertions.TUnit`, `JsonAssertions.TUnit`, `SseAssertions.TUnit`, `GrpcAssertions.TUnit`, `TracingAssertions.TUnit`, and `MetricsAssertions.TUnit`: release independently and target the same .NET TFM at any moment (LTS-anchored, multi-target during STS support windows; see the [TFM policy in CONVENTIONS.md](CONVENTIONS.md#tfm-policy) for the rotation schedule). **Mix versions freely.** Each package ships under SemVer with `EnablePackageValidation` strict-mode ApiCompat against its previous baseline, so binary breaks within a version line are caught at pack time.

For per-package release notes:

- [LogAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/LogAssertions.TUnit/blob/main/CHANGELOG.md)
- [SnapshotAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/SnapshotAssertions.TUnit/blob/main/CHANGELOG.md)
- [TimeAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/TimeAssertions.TUnit/blob/main/CHANGELOG.md)
- [MathAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/MathAssertions.TUnit/blob/main/CHANGELOG.md)
- [JsonAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/JsonAssertions.TUnit/blob/main/CHANGELOG.md)
- [SseAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/SseAssertions.TUnit/blob/main/CHANGELOG.md)
- [GrpcAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/GrpcAssertions.TUnit/blob/main/CHANGELOG.md)
- [TracingAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/TracingAssertions.TUnit/blob/main/CHANGELOG.md)
- [MetricsAssertions.TUnit CHANGELOG](https://github.com/JohnVerheij/MetricsAssertions.TUnit/blob/main/CHANGELOG.md)

## Pair with

- **[`LogAssertions.TUnit`](https://www.nuget.org/packages/LogAssertions.TUnit/):** fluent log assertions over `Microsoft.Extensions.Logging.Testing.FakeLogCollector`.
- **[`SnapshotAssertions.TUnit`](https://www.nuget.org/packages/SnapshotAssertions.TUnit/):** text-snapshot assertions for API-surface tests and similar deterministic-string scenarios. Coexists with Verify; covers the 80% case without coverage friction.
- **[`TimeAssertions.TUnit`](https://www.nuget.org/packages/TimeAssertions.TUnit/):** assertion-level timing budgets via `.And.WithinTimeBudget(...)`. Compose with any `IsApproximatelyEqualTo` chain for combined value+timing assertions.
- **[`JsonAssertions.TUnit`](https://www.nuget.org/packages/JsonAssertions.TUnit/):** fluent JSON assertions over `System.Text.Json`, HTTP response bodies (including RFC 7807 ProblemDetails), and source-generated `JsonSerializerContext` registration.
- **[`SseAssertions.TUnit`](https://www.nuget.org/packages/SseAssertions.TUnit/):** Server-Sent Events (SSE) wire-format assertions: event-count, field shape (`event:`, `data:`, `id:`, `retry:`), and stream content validation.
- **[`GrpcAssertions.TUnit`](https://www.nuget.org/packages/GrpcAssertions.TUnit/):** fluent gRPC outcome assertions (`ThrowsGrpcException` with `StatusCode` shorthands and detail refinements) plus the `GrpcCallBuilder` test-double helper.
- **[`TracingAssertions.TUnit`](https://www.nuget.org/packages/TracingAssertions.TUnit/)**: fluent OpenTelemetry distributed-tracing (`Activity` / span) assertions: operation name, tags, status, and parent/child and same-trace relationships, captured via a raw `ActivityListener` with no OpenTelemetry SDK dependency.
- **[`MetricsAssertions.TUnit`](https://www.nuget.org/packages/MetricsAssertions.TUnit/)**: fluent assertions over `System.Diagnostics.Metrics` instruments (counters, histograms, gauges), built on `MetricCollector`.

## Contributing

Issues and pull requests welcome. Before opening a PR:

- Run `dotnet build` and `dotnet test` locally; the CI pipeline enforces the same quality bar (zero warnings as errors, 90% line / 90% branch coverage minimum).
- Match the existing code style (`.editorconfig` is authoritative; `dotnet format` covers formatting).
- For new assertions, include a test for both the happy path and a representative failure case so the failure-message rendering is verified.

For larger ideas (new entry points, breaking changes, cross-cutting refactors), open a [Discussion](https://github.com/JohnVerheij/MathAssertions.TUnit/discussions) first to align on direction before investing implementation time.

See [CONTRIBUTING.md](CONTRIBUTING.md) for the full PR review checklist and API design principles, and [CONVENTIONS.md](CONVENTIONS.md) for the family-wide code conventions shared across `LogAssertions.TUnit`, `SnapshotAssertions.TUnit`, `TimeAssertions.TUnit`, `JsonAssertions.TUnit`, `SseAssertions.TUnit`, and this repo.

## License

[MIT](LICENSE). Copyright (c) 2026 John Verheij.
