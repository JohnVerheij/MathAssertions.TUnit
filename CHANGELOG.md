# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

> *History note:* All version sections were reformatted on 2026-07-05 for one-time
> [CONVENTIONS &sect;CHANGELOG](CONVENTIONS.md) conformance: forbidden sub-headers folded into
> the six Keep a Changelog headers, non-user-facing content removed (internal refactors, test
> counts, coverage numbers, CI and build hygiene, governance churn, roadmap notes), bullets
> kept in past-tense active voice with code-formatted API leads. The nuget.org Release Notes
> tab and the GitHub Release for each shipped version are unchanged. A CI `family-lint` gate
> keeps future sections conforming; each is frozen per Rule 7 once shipped.

## [Unreleased]

## [0.8.1] - 2026-12-25: failures keep the exception that caused them

### Changed

- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.92.1 to 1.95.10.

### Fixed

- **Every assertion** lost the exception of a source that threw, such as a delegate that computes the value. The failure named only its type. It is now the inner exception of the failure, so the test output shows its message and stack trace.

## [0.8.0] - 2026-12-15: the first analyzer, MATHA001, with a code fix

### Added

- **Analyzer `MATHA001`** (info), shipped in the MathAssertions.TUnit package (not in the core package): two or more consecutive statements of one block that each assert one component of the same value within the same tolerance, `await Assert.That(R.C).IsEqualTo(e).Within(t);` or `await Assert.That(R.C).IsApproximatelyEqualTo(e, t);` (also as a static call of either method that passes the source first; one that passes the expected value or the tolerance before the source, by name, evaluates them before it reads `R.C` and is left alone), and together assert every component of its type: `X` and `Y` of a `Vector2`, `X`, `Y` and `Z` of a `Vector3`, `X`, `Y`, `Z` and `W` of a `Vector4` or a `Quaternion`, and those of a type whose `X`, `Y` and `Z` are `double` and whose `W`, if it has one, is a `double` too. The receiver `R` is the same in every statement and free of side effects (a local, a parameter, `this`, or a chain of fields and properties without arguments, whose getters count as free of side effects, as the .NET design guidelines require, and as not throwing, as they ask too, a getter whose value changes by itself (`DateTime.Now`) included, which the single assertion reads earlier in a later statement's expected value; a static member counts too, its static constructor taken to be free of side effects and not to throw), and the tolerance `t` is the same constant or side-effect-free expression (which takes in built-in operators, conversions and the `Math` and `MathF` methods that take every argument by value, on such values, but not a user-defined operator or conversion, or one from `dynamic`); it may throw, as the first statement evaluates it before any check too, and for `float` components it is not an integer that the conversion to `float` can round (a constant `float` holds, an integer of at most 16 bits and an integer cast to `float` in the statement are fine), as the single assertion takes the tolerance as a `double`. Every expected value is a constant or free of side effects in the same way, as the single assertion reads `R` before it evaluates the expected values, in another order, and `t` after them. Every expected value but the first statement's also cannot throw, as the single assertion evaluates them all before it checks any component: an exception would take the place of an earlier statement's failure, and a `catch` around the statements would turn a failing test into a passing one. The first statement's may throw, but not together with a tolerance that can throw and that the statement passes before it, by name (`IsApproximatelyEqualTo(tolerance: t, expected: e)`), as C# evaluates arguments in the order they are written. Cannot throw: a constant; a read free of side effects, as `R` is, whose every member read on a value is read on `this`, on a value type, or on another value, such as a reference or a `Nullable<T>`, that the compiler's nullable analysis knows is not `null` before the statements, and is not oblivious, declared without nullable annotations (a dereference in one of the statements does not count, as the single assertion may evaluate a later read before it; the rule takes the flow state as given, and nullable analysis does not track a value from an unannotated API stored in an annotated local, a local set to `null` after a lambda that reads it is created, or a field a call sets to `null` after a check; property getters and static constructors are taken not to throw, as the .NET design guidelines ask); a built-in operator on `float` or `double` values; a built-in operator on integers, but not `/` or `%`, nor `+`, `-`, `*` or unary `-` in a `checked` context; an implicit numeric conversion, an explicit numeric one to `float` or `double`, an explicit numeric one outside a `checked` context that neither starts nor ends at `decimal`, and a cast to the same type; and the `float` and `double` overloads of the `Math` and `MathF` methods the README lists, which leave out `Clamp`, `Sign`, and `Round` with digits or a `MidpointRounding`. Left alone: a partial group; a comment, a preprocessor directive or a label passed explicitly (`Assert.That(v.X, "x axis")`) in or between the statements, which the fix would drop; an expected value with side effects, or of a kind the rule does not look into (`flag ? a : b`, `points[0].X`); an expected value that can throw after the first statement, such as an integer division, an operator on `decimal`, `Math.Clamp` or a read through a reference that nullable analysis does not know to be not `null` before the statements; a statement with a syntax error; a group that may be in an `Assert.Multiple()` scope, where each assertion reports its own failure: under a `using` statement or declaration whose resource calls `Assert.Multiple()` or has the type it returns, `IDisposable`, so that a scope held in a variable or returned by a helper counts, as does any other resource of that type; a statement that casts the result of `Assert.That` with a cast that can throw, which the fix would drop; and a group whose single assertion would call another `IsApproximatelyEqualTo`, such as one the project declares in an enclosing namespace, or another `That`, such as one for the value's type in a second class under `using static`. The diagnostic links to its README section. A blanket `dotnet_analyzer_diagnostic.severity = warning` in `.editorconfig`, which applies to every analyzer rule that is enabled by default and has no more specific severity entry, makes it a warning; `dotnet_diagnostic.MATHA001.severity = suggestion` takes precedence over it and keeps the rule informational.
- **Code fix for `MATHA001`:** replaces the statements with one assertion on the value, `await Assert.That(R).IsApproximatelyEqualTo(new Vector3(eX, eY, eZ), t);` for a `System.Numerics` type (named as the file can see it) or `await Assert.That((R.X, R.Y, R.Z)).IsApproximatelyEqualTo((eX, eY, eZ), t);` for `double` components, with the expected values in the order `X`, `Y`, `Z`, `W`, which changes nothing as they are free of side effects, and with a `checked` or `unchecked` around an expected value or the tolerance kept; fix all is supported. The failure lists the delta of every component instead of stopping at the first. The fix checks the same tolerance per component, except in these edge cases, where the single assertion is stricter than `Within`: a `float` difference that `Within`'s `float` subtraction rounded onto the tolerance now fails (the difference is formed in `double`); a negative or NaN tolerance now throws `ArgumentOutOfRangeException`; and an infinite tolerance no longer matches an infinity with a finite value or with the opposite infinity, for `float` and `double` components.

### Changed

- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.90.2 to 1.92.1.
- **`System.Numerics.Tensors`** minimum version raised from 10.0.15 to 10.0.16 on `net10.0`.
- **`System.Numerics.Tensors`** minimum version raised from 11.0.0 to 11.0.1 on `net11.0`.

## [0.7.0] - 2026-12-02: tolerance on component tuples, IsNormalized failures name the length

### Added

- **`IsApproximatelyEqualTo(expected, tolerance)` on `(x, y, z)` and `(x, y, z, w)` tuples of `double`** (`TupleAssertions`), and **`MathTolerance.IsApproximatelyEqual`** overloads for `(x, y, z)` and `(x, y, z, w)` tuples of `double`, which a `float`, `int` or `long` tuple converts to with no rounding to `float` (a `long` beyond 2^53 rounds to `double`): every component within the tolerance, compared in `double`, with the NaN and infinity rules of the scalar comparison. For a coordinate carried by a type that is not a `System.Numerics` vector, such as a message with `double` fields, without a projection to a `float` vector that rounds the values. The failure lists the actual tuple, the delta per component, and the components over the tolerance, named `X`, `Y`, `Z`, `W`. The fluent actual tuple is all `double`; `float` components go into a `Vector3` or `Vector4`, which hold them without rounding. There is no two-component form.

### Changed

- **BREAKING: `VectorAssertions.IsNormalized`, `VectorAssertions.HasMagnitudeApproximately` and `QuaternionAssertions.IsNormalized` return `AssertionResult` instead of `bool`**, so a failure names the length, how far it is from the expected one, and the components (`its length was 1.5, which differs from 1 by 0.5 (found <1.5, 0, 0>)`), where it showed the components alone. `Assert.That(...)` calls are unchanged; a direct call that used the `bool` now reads `.IsPassed`.
- **Failure texts for a delta that is not a finite number:** the `exceeded` line of a component-wise failure (`Vector2`, `Vector3`, `Vector4`, `Quaternion`, `Plane`, `Complex` and the tuples) names the two values of a NaN or infinite component, or of a difference past `double.MaxValue`, as `X (NaN vs 1)`, where it read `X (NaN > 0.1)`; a length that is not finite reads `its length was NaN, not 1`.
- **README:** the section on projecting a non-`System.Numerics` pose compares the `double` position fields as a tuple when the precision matters.

## [0.6.0] - 2026-11-16: angle tolerance, .NET 11, geometry and linear algebra in double

### Added

- **`MathTolerance.AngleDifferenceDegrees(double, double)` and `MathTolerance.AngleDifferenceDegrees(float, float)`:** the shorter arc between two angles in degrees, in `[0, 180]`: `359` and `1` are `2` apart and `180` and `-180` are `0` apart. Each angle is reduced to `[-180, 180]` first (the IEEE remainder, exact, so huge angles keep their precision and nothing overflows), and two angles on both sides of `180` are compared after one moves a full turn, so a difference of one ulp is not rounded to a full turn; a NaN or infinite angle gives NaN. The `float` overload computes in `double` and rounds once.
- **`MathTolerance.IsAngleApproximatelyEqual(double, double, double)` and `MathTolerance.IsAngleApproximatelyEqual(float, float, float)`:** `true` when the wrapped difference is at most the tolerance in degrees. A NaN or infinite angle never matches, not even NaN against NaN.
- **`ScalarAssertions.IsAngleApproximatelyEqualTo` for `double` and for `float`:** the fluent form, `await Assert.That(yawDegrees).IsAngleApproximatelyEqualTo(-180f, toleranceDegrees: 0.05f)`. The failure message shows the actual angle, the expected angle and the wrapped difference. The generator adds the public assertion classes `Double_IsAngleApproximatelyEqualTo_Double_Double_Assertion` and `Float_IsAngleApproximatelyEqualTo_Float_Float_Assertion` to `MathAssertions.TUnit`.
- **.NET 11:** both packages now target `net10.0` and `net11.0` (`net10.0` only before). `System.Numerics.Tensors` is 10.0.15 for `net10.0` and 11.0.0 for `net11.0`. The family policy is now to target every .NET version in Microsoft support (`CONVENTIONS.md`, "TFM policy").

### Changed

- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.81.10 to 1.85.0: 1.83.0 is the first TUnit with a `net11.0` asset, and 1.85.0 keeps TUnit's OpenTelemetry and ASP.NET Core packages on OpenTelemetry 1.20.x for `net10.0`, so a project with one version for all its TUnit packages gets no .NET 11 packages there.
- **`MathTolerance.IsPoseApproximatelyEqual` and `IsPoseApproximatelyEqualTo`:** a position whose distance is NaN (a NaN coordinate, or infinite coordinates that cancel) now fails; it used to pass because the distance was NaN and the comparison `NaN > tolerance` is `false`.
- **`Containment.ConvexHullContains` and `ConvexHullContainsPoint`:** a NaN point or a NaN hull vertex now fails (it passed), and a hull in which every face triangle is degenerate (zero area) now contains no point (it contained every point). The faces are computed in `double`, so a tiny but valid hull (sides near `1e-12`) is not taken for a degenerate one.
- **`Pointcloud.IsApproximatelyOnPlane`, `IsApproximatelyOnSphere` and the adapter assertions of the same names:** a cloud with a NaN point now fails (it passed).
- **`Sequences.IsMonotonicallyIncreasing`, `IsMonotonicallyDecreasing`, `IsStrictlyMonotonicallyIncreasing`, `IsStrictlyMonotonicallyDecreasing`, `IsSorted` and the adapter assertions of the same names:** a span containing NaN now returns `false`, a one-element span `[NaN]` included (NaN passed whenever its neighbors were ordered, and a single NaN was vacuously monotonic).
- **`Properties.IsCollinear` and `Properties.AreCoplanar` (and the adapter assertions):** a point with a NaN or infinite coordinate now returns `false` (an all-NaN set was collinear and coplanar, and one NaN point was ignored).
- **`MathTolerance.IsRotationallyEquivalent`, `HasAxisAngleApproximately`, `IsPoseApproximatelyEqual` and the adapter assertions:** a quaternion with a NaN or infinite component now never matches, not even itself; it used to take the componentwise fallback of the zero quaternion, where NaN equals NaN (`new Quaternion(float.NaN, 0, 0, 1)` against itself passed). The componentwise fallback at `1e-6` stays for the exactly-zero quaternion.
- **`Intersection.Intersects(Ray3D, AxisAlignedBox)`:** a ray whose origin has a NaN coordinate on an axis the ray runs parallel to now misses the box (it hit).
- **`LinearAlgebra.IsRotation` and the adapter assertion `IsRotation`:** now also requires the last column `0, 0, 0, 1` within the tolerance (`M14`, `M24`, `M34` near `0`, `M44` near `1`). A rotation that mixes W with X, Y or Z (for example `M14 = sin 0.5`) used to pass and now fails; `diag(1, 1, -1, -1)`, orthogonal with determinant `+1` and `M44 = -1`, now fails too. `IsOrthogonal` stays a pure 4x4 check and still accepts both. Rotations, `CreateScale(-1, -1, 1)` and the documented tolerance rows are unchanged.
- **`MathTolerance.IsRotationallyEquivalent`, `HasAxisAngleApproximately` and the adapter assertions:** now compute in `double` precision. A non-unit quaternion compared with itself or a scaled copy passes a tolerance such as `1e-12` (it could fail by the `float` rounding of its normalization), and the expected axis-angle rotation is built in `double`. A quaternion that cannot be normalized (the zero quaternion) is compared componentwise at a fixed tolerance of `1e-6`, the rule `IsPoseApproximatelyEqual` already had: the zero quaternion now matches itself and no real rotation (it matched nothing, itself included).
- **`Statistics` (all nine methods) and the statistics assertions:** the XML docs, both READMEs and a new README table now state what each method does with a NaN in the sample and the unit of each tolerance (the unit of the values; the squared unit for the variance; a multiple of the standard deviation for `sigmas`; percentiles on the scale 0 to 100). The behavior is unchanged.

### Fixed

- **`Properties.AreCoplanar`:** now picks the plane from a triple whose third point lies farther than the tolerance (a length) from the line through the first two, as `IsCollinear` does. It compared the length of a cross product (an area) with the tolerance, so a small point set passed whatever its shape: `(0, 0, 0)`, `(0.01, 0, 0)`, `(0, 0.01, 0)` and `(0, 0, 0.01)` were coplanar under a tolerance of `0.001`. Leading points within the tolerance of the first (coincident or near-coincident, as in `IsCollinear`) are skipped, as their direction is noise: with the second point 1e-4 from the first and a tolerance of 1e-3, the coplanar set `(0, 0, 0)`, `(0, 0, 1e-4)`, `(1, 0, 0)`, `(0, 1, 0)`, `(1, 1, 0)` is no longer rejected.
- **`MathTolerance.IsApproximatelyEqual<T>` (`ReadOnlyTensorSpan<T>`):** no longer overflows in the difference and now applies the scalar infinity rules under every tolerance. An unsigned `0` against `1` wrapped to a huge difference and compared unequal under a tolerance of `1`; `int.MinValue` against `0` threw `OverflowException`; `int.MaxValue` against `int.MinValue` wrapped to `-1` and compared equal under any tolerance of `1` or more. Under a tolerance of positive infinity, opposite-sign infinities and an infinity against a finite value returned `true`; they now return `false`, like the scalar overloads. A difference beyond the range of an integer type counts as larger than any tolerance. For `float` and `Half` elements the difference is formed in `double`, as in the scalar overloads: `16777216f` against `-1f` (`16777217` apart) was equal under a tolerance of `16777216f`.
- **`MathTolerance.HasAxisAngleApproximately`:** the expected axis is normalized in `double`. An axis such as `(1e30, 0, 0)` or `(1e-30, 0, 0)` keeps its direction (the first normalized to `(0, 0, 0)` and silently expected the identity, the second threw), so the `ArgumentException` now happens only for an axis of exactly zero length or with a NaN or infinite component.
- **`LinearAlgebra.AreParallel` and the adapter assertion `IsParallelTo`:** the lengths and the cross product are now computed in `double`, so the result no longer depends on the `float` range. Before, `(1e15, 0, 0)` against `(1e15, 1e12, 0)` (a sine of `1e-3`) failed under a tolerance of `1e-2`, and `(1e20, 0, 0)` against the orthogonal `(0, 1e-3, 0)` passed as parallel under `1e-4`, because the squares overflowed. The limit of about `1.8e19` is gone.
- **`NumberTheory.IsDivisibleBy` and the adapter assertion:** now returns `true` for a divisor of `1` or `-1`, including `long.MinValue` with `-1` (it threw `OverflowException`).
- **`Statistics.HasMedianApproximately`:** the even-length midpoint no longer loses a denormal: the median of `[double.Epsilon, double.Epsilon]` is `double.Epsilon` (it was `0`, the result of halving each operand). The midpoint is correctly rounded: `[double.Epsilon, 2 * double.Epsilon]` gives `2 * double.Epsilon`, `[1, 1e16]` gives `5e15`. Large values still do not overflow.
- **`Statistics.MeanAndVariance`, `HasMeanApproximately`, `HasStdDevApproximately`, `IsWithinSigmasOfMean` and `AreAllWithinSigmasOfMean`:** the mean of a finite sample is now exact: the values are summed exactly and the sum divided by the count is rounded once to the nearest `double`, in any order and at any magnitude. The mean of `[double.MaxValue, -double.MaxValue]` is `0` (it was infinite, as the difference of the two overflowed), `[2^500, 2^200, 1, -2^200, -2^500]` has the mean `0.2`, and `[0.5, -0.5, 2 * double.Epsilon]` has the mean `double.Epsilon`. The variance comes from the sample centered on its smallest value and scaled by a power of two of its spread, so its squares neither overflow nor underflow, and values only a few units in the last place apart keep their variance (`[1 + 2^-52, 1]` has the variance `2^-105`). The standard deviation of `[1e200, 3e200]` is `1.41e200` and that of `[1e-200, 3e-200]` is `1.41e-200` (the variance overflowed or underflowed, so the checks saw infinity or zero). The sigma checks keep their envelope as a mantissa and a power of two, so it neither overflows nor rounds in the denormal range: an outlier no longer passes an infinite envelope (`[0, 0, 0, 0, 0, 0, 0, 0, 0, 1e200]` fails at one sigma), `[-double.MaxValue, double.MaxValue]` fails at half a sigma (each value is about 0.707 standard deviations from the mean), and a tiny sigma count or a sample of denormals is judged as precisely as any other. The variance itself is infinite only when it does not fit in a `double`. The mean can differ from 0.5.1 in the last digit (it is now the correctly rounded mean; the running mean was often one unit in the last place off), and so can the variance.
- **`Statistics.HasSumApproximately`:** the sum of a finite sample is now exact, rounded once to the nearest `double`, in any order: `[double.MaxValue, double.MaxValue, -double.MaxValue]` sums to `double.MaxValue` (a running sum overflowed and reported infinity), and `[1e300, 1e200, 1, -1e200, -1e300]` sums to `1` (it was `0`). The sum is infinite only when it does not fit.
- **`Statistics.HasPercentileApproximately`:** two equal neighbors now give exactly that value; the interpolation `a * (1 - f) + b * f` of `3.3` and `3.3` at 7 percent was `3.2999999999999994`, which failed a tolerance of zero.
- **`Sequences.IsArithmeticProgression` and `IsGeometricProgression`:** a sequence that contains a NaN or an infinity now returns `false`; a NaN difference or ratio equaled itself, so `[1, NaN, NaN]` and `[NaN, NaN, NaN]` were progressions.
- **`LinearAlgebra.AreLinearlyIndependent`:** a vector with a NaN or infinite component now makes the result `false` for every count of vectors (a pair read "not parallel" off the NaN and was independent). The length of a single vector and the triple product of three are computed in `double`, so `(1e-30, 0, 0)` is independent under a tolerance of `1e-35` and three vectors of length `1e-20` have a volume of `1e-60` (both underflowed to zero).
- **`LinearAlgebra.AreOrthogonal` and `AngleBetween`:** the dot and cross products are computed in `double`. `(1e20, 1e20, 0)` and `(1e20, -1e20, 0)` are orthogonal (the `float` products overflowed and the sum was NaN), and `(1e-30, 0, 0)` and `(0, 1e-30, 0)` are `pi / 2` apart (the products underflowed and the pair read as a zero vector, angle `0`).
- **`Properties.IsCollinear`:** the differences, lengths and cross products are computed in `double`, as in `AreCoplanar`. Finite points whose `float` difference overflowed (`(3e38, 0, 0)` against `(-3e38, 0, 0)`) gave a NaN distance that passed every further point, and an edge of `1e-30` underflowed to zero length under a tolerance of zero.
- **`Properties.IsDegenerate`:** the area is computed in `double`, so a tiny triangle (sides of `1e-25`) is not degenerate under a tolerance of zero (its `float` area underflowed to zero).
- **`Containment.Contains(Sphere, Vector3)`, `Contains(AxisAlignedBox, Sphere)`, `Intersection.Intersects(Sphere, Sphere)` and `Intersects(Ray3D, Sphere)`:** computed in `double`. Squares of `float` distances overflowed (a sphere of radius `1e20` contained a point at `1e30`) or underflowed (a sphere of radius `1e-25` contained a point at `2e-25`), a box contained a sphere that stuck out by one `float` ulp, and the ray test lost every digit for a distant sphere (it subtracted two squares of `1e60`; it now measures the perpendicular distance).
- **`Intersection.Intersects(Ray3D, Sphere)`:** no longer needs an exactly unit direction. The projection is divided by the squared direction length, so a direction normalized in `float` (a rounding away from unit length) hits a sphere centered on the ray `1e9` away, and a direction of any length gives the answer of the unit one; a zero direction hits only when the origin is inside the sphere.
- **`Distance.DistanceFrom` (plane, segment, triangle), `Pointcloud.IsApproximatelyOnPlane`, `IsApproximatelyOnSphere` and `HasCentroidAt`:** computed in `double`. A segment from `(-3e38, 0, 0)` to `(3e38, 0, 0)` gave NaN, a segment of length `1e-30` read as a point, a triangle of side `1e-25` measured the distance to its first vertex (and underflowed to zero), and the centroid of two points at `3e38` overflowed to infinity in the `float` sum.
- **`MathTolerance.IsApproximatelyEqual(float, float, float)` (and the `float` span overload):** the difference is formed in `double`. The `float` subtraction rounds, so `16777216f` and `-1f` (`16777217` apart) were equal under a tolerance of `16777216f`.
- **`MathTolerance.IsRelativelyAndAbsolutelyClose`:** two equal zeros are close under an infinite relative tolerance (the bound `infinity * 0` was NaN, and `Math.Max` passed it on).
- **`IsRotationallyEquivalentTo` failure message:** the dot and the normalized quaternions shown are the ones the check computed, in `double`. The `float` normalization of a quaternion near the identity rendered `|dot| = 1` for a check that failed on `0.99999999875`, and the zero quaternion rendered `NaN`; it now says that the quaternion cannot be normalized and is compared componentwise.

## [0.5.1] - 2026-11-09: cookbook for the geometric checks, SPDX 3.0 SBOM

Patch release. No API or behavior change.

### Changed

- **README:** copy-paste examples for `HasAngleBetweenApproximately`, the scale-invariant `IsParallelTo`, `IsNormalized` (vector and quaternion), and `IsRotation`; a note that only `PoseRenderer` needs `using MathAssertions.Render;`; and a corrected sentence that still called per-axis delta rendering future work, although it shipped in 0.2.0.
- **SBOM:** both packages embed an SPDX 3.0 software bill of materials (SPDX 2.2 before), like the other packages of the family.
- **`TUnit.Assertions`** and **`TUnit.Core`** minimum versions raised from 1.54.0 to 1.81.10, and **`System.Numerics.Tensors`** from 10.0.9 to 10.0.14.
- **Package metadata:** the project URL of both packages now points to `https://mathassertions.dev`, and the NuGet tags now include `testing` and `dotnet`.
- **README:** now says that adapters for other test frameworks (NUnit, xUnit, MSTest) are not planned; the family targets TUnit.
- **Core README:** now says that adapters for other test frameworks (NUnit, xUnit, MSTest) are not planned; the family targets TUnit.
- **README (namespaces):** now lists the real namespaces (`MathAssertions.TUnit`, `TUnit.Assertions.Extensions`, `MathAssertions`, `MathAssertions.Geometry3D`, `MathAssertions.Render`).
- **README (`using` directives):** now says that the geometry samples need `using MathAssertions.Geometry3D;`, and no longer says that `System.Numerics` is the only extra `using`. The package README says the same.
- **README (adapter classes):** now counts thirteen adapter classes instead of twelve, in the README and the package README, and no longer calls the geometry surface "complete".
- **README (`IsCloseTo` samples):** the `Vector3.Distance` and per-axis samples now cast the `float` values to `double` so they compile.
- **README (protobuf sample):** the projection now casts its fields to `float`.
- **README (pose projection):** now warns that the cast from `double` to `float` can turn distinct positions into the same `Vector3`, so a pose assertion can pass despite a position error, and says to compare the original `double` fields when that precision matters.
- **README (failure diagnostics):** now describes what the failure messages contain, per compound type, instead of showing an exact layout. The package README says the same.
- **README (failure diagnostics, TUnit wrapper):** now says that TUnit prints `Expected ...` and `but ...` around the message, with "to satisfy" plus the method as the expectation.
- **README (NaN scope):** the NaN and infinity claims are now scoped to the tolerance comparisons, and the README says that pose position, pointcloud on-plane and on-sphere, convex-hull containment, and monotonic-sequence checks do not reject NaN. The package and core READMEs say the same.
- **README (NaN table):** now documents `NaN` vs `NaN` as `true` under any valid tolerance, in the README and the package README.
- **README (infinity table):** now says that the generic `ReadOnlyTensorSpan<T>` overload does not follow the infinity rows: under a tolerance of positive infinity it returns `true` for opposite-sign infinities and for an infinity against a finite value. The core README says the same.
- **README (tolerance precision):** now says that the `double` tolerance is kept and the component difference is computed in `double`, instead of claiming that a cast to `float` would round `1e-9` to zero.
- **README (scalar assertions):** now says that `ScalarAssertions` has fluent `IsApproximatelyEqualTo` for `double` and `float`.
- **Package README (`ScalarAssertions`):** now says that only `IsApproximatelyEqualTo` and `IsCloseInUlpsTo` have `float` overloads.
- **README (`IsParallelTo`):** now says that the scale-invariant check applies to vectors longer than the tolerance, that a shorter vector counts as parallel to anything, and that the check holds only while both lengths and their product stay below about `1.8e19`, because the lengths and the cross product are computed in `float`.
- **README (`IsRotation`):** the cookbook comment now says that two checks must both pass, `M * M^T = I` and determinant `+1`, each within the tolerance: a reflection fails under any tolerance below `2`; in an affine matrix (last column `0, 0, 0, 1`) a translation or a scale factor other than `+1` or `-1` fails unless both checks stay within the tolerance; `CreateScale(-1, -1, 1)` passes as a 180-degree rotation; and the whole 4x4 matrix is checked, not the affine form, so a 4D rotation that mixes W with X, Y or Z passes.
- **README (number theory):** now says that `IsDivisibleBy(long.MinValue, -1)` throws `OverflowException`, next to the `long.MinValue`-aware GCD and LCM claim.
- **Core README (static classes):** now lists `PoseRenderer` (`MathAssertions.Render`) next to the five static classes, and no longer says "six static classes" followed by five names.
- **Core README (stability):** now says that breaking changes before 1.0 bump the minor version, like the README.
- **Core README (failure messages):** now describes the failure-message renderer as internal and unstable.
- **`MathTolerance.IsApproximatelyEqual`:** the `Vector3` XML docs now say that the `double` tolerance is kept and the difference is computed in `double`.
- **`MathTolerance.IsApproximatelyEqual<T>` (`ReadOnlyTensorSpan<T>`):** the XML docs now say that infinities are compared through `T.Abs(a - b) > tolerance` instead of the scalar infinity rules, which differs from the scalar overloads under a tolerance of positive infinity.
- **`MathTolerance.IsCloseInUlps`:** the XML docs now say that the distance counts steps between adjacent representable values (adjacent values are distance 1) and that values of opposite sign, even `double.Epsilon` and its negation, return `false`.
- **`MathTolerance.RotationAngleDegrees`:** the XML docs now say that a quaternion compared with itself yields zero or a value within about `1e-14` degrees, instead of exactly zero.
- **`MathTolerance.ExtractAxisAngle`:** the XML docs now say that the extracted angle lies in `[-180, 180]` degrees and that its sign is aligned by the axis dot product. The internal failure-message renderer docs say the same.
- **`Sequences.IsArithmeticProgression`:** the XML docs, and those of the adapter method, now say that every difference is compared with the first one, not with the adjacent one.
- **`Sequences.IsGeometricProgression`:** the XML docs, and those of the adapter method, now say that every ratio is compared with the first one, not with the adjacent one.
- **`LinearAlgebra.AreParallel`:** the XML docs now say that the check is scale-invariant only for vectors longer than the tolerance, and only while both lengths and their product stay below about `1.8e19` (`float` range).
- **`LinearAlgebra.IsRotation` and `LinearAlgebra.IsOrthogonal`:** the XML docs, and those of the adapter method `IsRotation`, now say that both checks of `IsRotation` must pass within the tolerance, that a reflection fails only under a tolerance below `2`, that in an affine matrix a translation or a scale fails only once one of the checks exceeds the tolerance, that a scale of `-1` keeps a matrix orthogonal (so `CreateScale(-1, -1, 1)` is a rotation), and that the affine form is not checked, so a 4D rotation that mixes W with X, Y or Z passes.
- **`NumberTheory.IsDivisibleBy`:** the XML docs now say that `long.MinValue` with a divisor of `-1` throws `OverflowException`.
- **`Intersection` (class):** the XML docs now say that only ray-plane and ray-triangle have an `out float t` overload, that ray-sphere and ray-AABB are boolean only, and that `t` is the ray parameter of the hit point `origin + t * direction`, a distance only for a unit direction.
- **`Intersection.Intersects(Ray3D, Plane, out float)`:** the XML docs now say that `t` is `0` for a parallel ray and the computed negative `t` when the plane is behind the ray.
- **`Intersection.Intersects(Ray3D, Triangle3D, out float)`:** the XML docs now say that the hit requires the ray parameter `t > 1e-7` (a threshold on the parameter, not on a distance), so an origin on the triangle is not a hit, and what `t` is in each `false` case.
- **`Intersection.Intersects(Ray3D, Sphere)`:** the XML docs now say that the ray direction must be a unit vector.
- **`Ray3D`:** the XML docs now say that ray-sphere needs a unit direction and that the parallel tests use an absolute epsilon of `1e-7` (ray-plane on `|direction . normal|`, ray-triangle on `|direction . (edge2 x edge1)|`, ray-AABB per direction component, where a near-zero component only requires the origin to lie inside that axis's slab).
- **`PoseAssertions`:** the XML docs now say that the `Matrix4x4` overload assumes unit scale instead of saying that scale is ignored.
- **`Containment.ConvexHullContains`:** the XML docs no longer promise automatic triangulation in 0.2.0.
- **`Statistics.HasPercentileApproximately`:** the XML docs now describe the rank `p/100 * (N - 1)` (NumPy "linear", Excel `PERCENTILE.INC`) instead of citing NIST/SEMATECH.

## [0.5.0] - 2026-06-14: scale-invariant parallelism, angle and rotation assertions

Minor release. Fixes the scale-dependence of the parallel check and adds an angle-between assertion and a proper-rotation matrix assertion.

### Added

- **`Assert.That(vector).HasAngleBetweenApproximately(other, expectedRadians, tolerance)`** asserts the unsigned angle between two vectors (on `[0, pi]`) is within tolerance of an expected value. The angle is computed as `atan2(|u x v|, u . v)`, which stays accurate across the whole range where `acos` of the normalized dot product loses precision near `0` and `pi`. `LinearAlgebra.AngleBetween(u, v)` exposes the same computation on the framework-agnostic core.
- **`Assert.That(matrix).IsRotation(tolerance)`** asserts a `Matrix4x4` is a proper rotation: orthogonal (`M * M^T = I`) with determinant `+1`. Reflections (determinant `-1`) and matrices carrying translation or scale are rejected. Exposed on the core as `LinearAlgebra.IsRotation`.

### Fixed

- **`AreParallel` / `IsParallelTo` are now scale-invariant.** The check compared the raw cross-product magnitude `|u x v|` against an absolute tolerance, so whether two vectors read as parallel depended on their length, not just their direction: the same angular deviation passed at unit scale and failed at large scale. It now compares the sine of the angle, `|u x v| / (|u| |v|)`, against the tolerance (an angular measure), the same normalization the package already applied in `IsCollinear`. A zero or shorter-than-tolerance vector is still treated as parallel to any vector. Tolerances chosen for unit vectors are unchanged in meaning; tolerances applied to non-unit vectors now express an angle rather than a magnitude.

## [0.4.3] - 2026-06-12: double-precision magnitude for IsNormalized and HasMagnitudeApproximately

Patch release. Computes vector and quaternion magnitudes in double precision so a tight tolerance reflects the value's actual deviation from unit length rather than single-precision arithmetic noise. No public API change.

### Fixed

- **`IsNormalized` (Vector3 and Quaternion) and `HasMagnitudeApproximately` (Vector3) now compute the magnitude in double precision.** They previously called `System.Numerics.Vector3.Length()` / `Quaternion.Length()`, which compute the dot product and square root in `float`. The residual single-precision error could defeat a tight tolerance: a quaternion normalized to float precision could fail `IsNormalized` at a small tolerance, and at large coordinates the float square overflows to infinity, which makes `HasMagnitudeApproximately` unsatisfiable. The components now widen to `double` before the sum of squares and the square root, the same widening already used for `PositionDistance` and the `0.4.1` quaternion-angle fix. The comparison semantics and the meaning of `tolerance` are unchanged.

## [0.4.2] - 2026-06-05: pose-tolerance migration and projection docs

Documentation and release-tooling patch. No code, public API, or behavior change; the `0.4.1` ApiCompat baseline surface is unchanged.

### Changed

- README adds a **"Migrating from a per-component quaternion tolerance"** note under the pose section: `rotationToleranceDegrees` is a geodesic angle in degrees, not a per-component quaternion delta, so a component epsilon must not be reused as the rotation tolerance. The note gives the rough angle-to-component mapping (a component tolerance `epsilon` corresponds to about `115*epsilon` degrees) so a fresh degrees value can be chosen.
- README adds a **"Projecting a non-`System.Numerics` pose"** example: `IsPoseApproximatelyEqualTo` operates on `System.Numerics`, so a pose arriving as another shape (for example a protobuf message with separate position and orientation fields) is projected to `Vector3` / `Quaternion` first, with a short conversion snippet.
- The packed package README cross-references the migration note from the `PoseAssertions` entry.

## [0.4.1] - 2026-06-03: rotation-angle self-comparison and degenerate-orientation fixes

Bug-fix release. No public API signature change.

### Fixed

- **`IsPoseApproximatelyEqualTo`** (and the `Matrix4x4` overload `IsRigidTransformApproximatelyEqualTo`, and the underlying `MathTolerance.RotationAngleDegrees`) reported a non-zero rotation angle for a pose compared with itself, failing on identical inputs. The geodesic angle was computed as `2 * acos(|dot|)`, and `acos` has infinite slope at `dot = 1`, so the residual float error of normalizing a non-unit quaternion (any quaternion whose magnitude is not exactly 1) was amplified into a spurious angle large enough to exceed a tight rotation tolerance. The metric is now the numerically-stable `theta = 2 * atan2(||imag(q1 * conj(q2))||, |real(q1 * conj(q2))|)`, which is well-conditioned across the whole 0-180 degree range, and both quaternions are normalized in double precision before measuring (a quaternion and any positive scalar multiple are the same rotation), so a quaternion compared with itself now measures exactly zero.
- **`IsPoseApproximatelyEqual`** now handles a degenerate, non-normalizable orientation (squared magnitude underflows to zero, e.g. `default(Quaternion)` = `(0, 0, 0, 0)`), which has no defined geodesic angle. The orientation half falls back to a componentwise comparison against a tight fixed tolerance, independent of the caller's rotation tolerance: the rotation tolerance is a degrees value, and reusing it would be far too permissive (a tolerance of 1 or more would accept a zero quaternion as equal to a real rotation, whose nearest component delta is at most 1). So a default-pose round-trip (`(0,0,0,0)` vs `(0,0,0,0)`) passes, while `(0,0,0,0)` compared with a real rotation fails regardless of the angular tolerance, with the combined diagnostic naming the rotation half.

## [0.4.0] - 2026-06-02: pose and rigid-transform approximate-equality assertions

Feature release. Adds the pose assertion the package's `PoseRenderer` was waiting for: a pose is a position and an orientation together, so `IsPoseApproximatelyEqualTo` compares both halves in one call with separate position (length) and rotation (degrees) tolerances and one combined diagnostic that names which half missed.

### Added

- **`Assert.That((position, orientation)).IsPoseApproximatelyEqualTo((expectedPosition, expectedOrientation), positionTolerance, rotationToleranceDegrees)`** (TUnit adapter) compares a `(Vector3, Quaternion)` pose in one call. The two halves use separate tolerances because they carry different units: a Euclidean position distance and a geodesic rotation angle in degrees. On failure the combined message renders both poses and the measured position and rotation deltas, flagging which half exceeded its tolerance. The orientation comparison uses the SO(3) metric, so a quaternion and its negation are the same rotation. Source-generated via `[GenerateAssertion]`.
- **`Assert.That(matrix).IsRigidTransformApproximatelyEqualTo(expectedMatrix, positionTolerance, rotationToleranceDegrees)`** (TUnit adapter) is the `Matrix4x4` overload (a pose is a rigid transform). Translation is read from `Matrix4x4.Translation` and rotation via `Quaternion.CreateFromRotationMatrix`; the overload assumes a rigid transform (orthonormal rotation, unit scale).
- **`MathTolerance.IsPoseApproximatelyEqual(...)`, `RotationAngleDegrees(Quaternion, Quaternion)`, and `PositionDistance(Vector3, Vector3)`** (framework-agnostic core) back the assertions: the geodesic rotation angle in degrees, the double-precision Euclidean position distance, and the combined pose predicate.

### Changed

- **TUnit dependency bumped `1.44.0` -> `1.44.39`** (and the external-consumer smoke-test pin). 1.44.39 carries the `[GenerateAssertion]` source-generator fix for value-type optional parameters; no behavioral change for this package, taken for family lockstep.

## [0.3.0] - 2026-05-14: PoseRenderer + family dependency lockstep

Feature release. Lockstep version bump for both packages. Adds the first concrete renderer under the family-shared `*.Render` namespace convention and brings the dependency pins back into lockstep with the rest of the assertion family. No breaking changes; the public surface grows by one additive namespace.

### Added

- **`MathAssertions.Render.PoseRenderer`**, a pure static renderer that turns a 3D pose into deterministic, snapshot-friendly text. `Render(Vector3, Quaternion, double)` emits a two-line block: a `pos: (x, y, z) tol=t` line and a `quat: (x, y, z, w) tol=t` line; the `Render(Vector3, double)` and `Render(Quaternion, double)` overloads emit the position or orientation line alone.
  - **Self-contained and snapshot-framework-agnostic.** The renderer takes no dependency on `SnapshotAssertions.TUnit`; the canonical pairing is the two-line `Assert.That(PoseRenderer.Render(...)).MatchesSnapshot()` composition.
  - **Orientation rendered verbatim.** The quaternion sign is not canonicalized, so a regression that flips a quaternion sign surfaces as a snapshot diff. Callers asserting rotational equivalence rather than component identity use `IsRotationallyEquivalentTo` instead.
  - **The tolerance is recorded, not applied.** The renderer performs no comparison; it echoes the supplied tolerance into the output so a tolerance silently loosened during a refactor surfaces as a snapshot diff.
  - **Deterministic formatting.** Components use the invariant-culture `F6` fixed format, the tolerance the invariant-culture `G` general format. Lines are terminated with the literal LF byte, never `Environment.NewLine`, so a baseline committed on one OS stays byte-stable for test runs on every other.

### Changed

- Bumped `Microsoft.SourceLink.GitHub` `10.0.203` -> `10.0.300`.
- **New cookbook section "Pin a pose as a snapshot"** in `README.md`. Worked example pairing `PoseRenderer.Render` with `MatchesSnapshot()` from `SnapshotAssertions.TUnit`.

## [0.2.0] - 2026-05-12: per-component delta diagnostics, axis-angle assertions, family lockstep

Feature release. Lockstep version bump for both packages.

### Added

- **Rich per-component failure-message rendering** for the compound `IsApproximatelyEqual` overloads (`Vector2`, `Vector3`, `Vector4`, `Quaternion`, `Matrix4x4`, `Plane`, `Complex`, `ReadOnlySpan<double>`, `ReadOnlySpan<float>`) plus `IsRotationallyEquivalent` and `IsGeometricallyEquivalent`. Each renderer surfaces three sections under an expectation header: `actual:` echoing the value, `delta:` showing the absolute per-axis / per-cell / first-failing-element difference, and `exceeded:` naming the components whose delta crossed tolerance. The exceeded classification routes through the boolean predicate itself (`MathTolerance.IsApproximatelyEqual`), so equal-special-value pairs (NaN vs NaN, same-sign infinity vs same-sign infinity) are correctly treated as equal even though their absolute delta is NaN. Plane geometric equivalence additionally renders the delta against both the direct and the sign-flipped candidate representation. Numeric formatting is `CultureInfo.InvariantCulture` `G`-form throughout so the rendered text is stable across locales. The renderer type itself is internal (consumed via `[InternalsVisibleTo]` by the adapter assembly); failure-message text remains explicitly not part of the stable public surface.
- **`MathTolerance.HasAxisAngleApproximately(Quaternion, Vector3, double, double)`**. Asserts a quaternion, viewed as a rotation in axis-angle form, lies within tolerance of the rotation `expectedAngleDegrees` degrees around `expectedAxis`. Normalizes both inputs internally; rejects zero-length expected axis with `ArgumentException`. Uses the rotational-equivalence formulation under the hood (`|dot(unit_q, unit_expected)| >= 1 - tolerance`) so every edge case is handled uniformly: the SO(3) `q` vs `-q` double cover; the 180-degree boundary where `(axis, +180)`, `(axis, -180)`, and `(-axis, +/-180)` all encode the same rotation; non-unit inputs. Reference: Hanson, *Visualizing Quaternions*, &sect;4.6.
- **`QuaternionAssertions.HasAxisAngleApproximately`**. Fluent entry point delegating to `MathTolerance.HasAxisAngleApproximately`. Failure messages render the extracted axis, the extracted angle in degrees, and the delta angle (in the shorter-arc form modulo 360 degrees, so 359 vs 1 renders as 2 not 358).
- **Rich failure messages on every adapter `IsApproximatelyEqualTo` chain** (`Vector2` / `Vector3` / `Vector4` / `Quaternion` / `Matrix4x4` / `Plane` / `Complex` / `double[]` / `float[]`) plus `IsRotationallyEquivalentTo` and `IsGeometricallyEquivalentTo`. Generated extension methods now invoke the per-component renderer on mismatch instead of returning a static expectation-only template.

### Changed

- **Compound `IsApproximatelyEqualTo` source-method return types changed from `bool` to `TUnit.Assertions.Core.AssertionResult`.** This applies to the static helpers in `VectorAssertions`, `QuaternionAssertions`, `MatrixAssertions`, `PlaneAssertions`, `ComplexAssertions`, `ArrayAssertions`, plus `IsRotationallyEquivalentTo` and `IsGeometricallyEquivalentTo`. The change enables the rich per-component failure-message rendering; the corresponding generated TUnit chain extensions (`Assert.That(x).IsApproximatelyEqualTo(...)`) are unaffected at the chain-syntax level. Consumers calling the static helpers directly (rather than through `Assert.That`) need to read `.IsPassed` off the returned `AssertionResult`.
- **Reframing carry-forward.** Package descriptions, tags, and README taglines reframed from "tolerance-aware numeric assertions" / "math-assertion DSL" to "math assertion library" to match the actual surface (tolerance comparisons, sequences, statistics, linear algebra, number theory, 3D geometry). Affects `<Description>` and `<PackageTags>` in both csprojs (so the nuget.org listing reflects the broader scope), the tagline in the root `README.md`, and the taglines in `src/MathAssertions.TUnit/README.md` and `src/MathAssertions/README.md`. No API surface change here.
- Bumped `TUnit` / `TUnit.Assertions` / `TUnit.Core` `1.43.11` -> `1.44.0`.
- **Cookbook entries** on `IsApproximatelyEqualTo` (component-wise) vs `IsRotationallyEquivalentTo` for `Quaternion` (the SO(3) `q` vs `-q` double-cover) and vs `IsGeometricallyEquivalentTo` for `Plane` (the `(n, d)` vs `(-n, -d)` sign flip), with worked examples in both READMEs.
- **Cookbook entry** on asserting a quaternion is the zero-valued sentinel using `IsApproximatelyEqualTo(Quaternion.Zero, tolerance)`.
- **New `HasRoundtripIdentity` cookbook entry** in both READMEs documenting the existing framework-agnostic primitive with three worked examples (Sin / Asin, degree / radian, encode / decode delegate pair).
- **"NaN and infinity semantics" section** in `src/MathAssertions.TUnit/README.md` mirroring the table already in the root README.

## [0.1.0] - 2026-05-09: seven-cluster tolerance-aware core and full TUnit adapter parity

The wider catalog. 0.1.0 expands the framework-agnostic core from a 3-method skeleton (scalar, Vector3) into a ~85-method tolerance-aware mathematical-assertion library across seven clusters, and brings the `MathAssertions.TUnit` adapter to parity so consumers can write `await Assert.That(value).Method(...)` for the entire core surface. Both packages remain AOT-compatible, trimmable, and reflection-free in the assertion path.

### Added

**`MathTolerance` tolerance primitives**

- ULP-distance equality (`IsCloseInUlps` for `double`/`float`); positive and negative zero compare equal regardless of distance, opposite-sign operands never within finite ULPs, NaN handling matches the absolute-tolerance overloads.
- Combined relative + absolute tolerance (`IsRelativelyAndAbsolutelyClose`) per Knuth, *TAOCP Vol. 2*; absolute term is the floor near zero, relative term scales with magnitude.
- `IsFinite(double)` / `IsFinite(float)`, `IsNonNegativeFinite(double)`, `IsProbability(double)` (`[0, 1]`), `IsPercentage(double)` (`[0, 100]`) domain predicates.
- `HasRoundtripIdentity(double, Func<double,double>, Func<double,double>, double)`: invertible-transformation check; double-only on purpose, consumers compose their own predicate for other types.

**`System.Numerics` compounds**

- Component-wise `MathTolerance.IsApproximatelyEqual` for `Vector2`, `Vector4` (alongside the existing `Vector3` overload), `Quaternion`, `Matrix4x4`, `Plane`, `Complex`. Components widen to `double` before comparison so a tight `double` tolerance is honored at full precision (M-1 fix from the 0.1.0 plan).
- `IsRotationallyEquivalent(Quaternion, Quaternion, double)`: SO(3) double-cover view treating `q` and `-q` as the same rotation. Normalizes inputs internally so non-unit operands produce the correct verdict (Hanson, *Visualizing Quaternions*, &sect;4.6; M-2 fix).
- `IsGeometricallyEquivalent(Plane, Plane, double)`: plane equivalence under the `(n, d) ~ (-n, -d)` sign flip (M-3 fix).
- `IsApproximatelyEqual(ReadOnlySpan<double>, ...)` and `(ReadOnlySpan<float>, ...)` for element-wise comparison; length mismatch returns `false` rather than throwing.
- Generic `IsApproximatelyEqual<T>(ReadOnlyTensorSpan<T>, ReadOnlyTensorSpan<T>, T) where T : INumber<T>`: element-wise tolerance comparison for `System.Numerics.Tensors.ReadOnlyTensorSpan<T>`. Shape mismatch returns `false`. NaN handling matches the floating-point scalar overloads. Iteration uses the tensor span's enumerator so strided shapes from slicing work correctly.

**`Sequences` over `ReadOnlySpan<double>`**

- Monotonicity (strict and non-strict, increasing and decreasing), `IsSorted`, `IsBounded` with NaN-aware element check, arithmetic and geometric progressions with tolerance, `ConvergesTo` (last value within tolerance of a limit), `IsCauchyConvergent` (single-step proxy of the Cauchy criterion), and generic `HasLength<T>` / `HasMinLength<T>` length predicates over any `ReadOnlySpan<T>`. The geometric-progression zero check uses a bit-magnitude mask so both `+0` and `-0` are caught without tripping the operator-`==` floating-point analyzer flag.

**`Statistics` over `ReadOnlySpan<double>`**

- `MeanAndVariance`: numerically stable single-pass mean + unbiased sample variance via Welford's online algorithm (Knuth, *TAOCP Vol. 2*, &sect;4.2.2).
- `HasMeanApproximately`, `HasVarianceApproximately`, `HasStdDevApproximately`, `HasSumApproximately`, `HasMedianApproximately`.
- `HasPercentileApproximately`: linear interpolation between adjacent ranks per the NIST/SEMATECH e-Handbook of Statistical Methods &sect;1.3.5.6. Validates the percentile is in `[0, 100]` and not NaN.
- `IsWithinSigmasOfMean(value, sample, sigmas)` and `AreAllWithinSigmasOfMean(values, sigmas)`. The latter computes mean and standard deviation once and reuses them across all element checks (O(N), not the O(N^2) shape that per-element delegation would produce).
- Median uses `a/2 + b/2` and percentile uses the convex-combination lerp `a*(1-f) + b*f` so very-large finite operands do not overflow to infinity.
- `AreAllWithinSigmasOfMean` uses the `!(<= )` idiom so NaN-poisoned thresholds short-circuit to false rather than the `>` form's vacuous true.

**`LinearAlgebra` invariants**

- `Matrix4x4`: `IsSymmetric`, `IsOrthogonal` (`M*M^T ~= I`), `IsIdentity`, `HasDeterminantApproximately`, `HasTraceApproximately`, `IsInvertible`.
- `Vector3` pair: `AreOrthogonal`, `AreParallel` (zero vector treated as parallel to every other vector), `AreLinearlyIndependent` over `ReadOnlySpan<Vector3>` (triple-product test for sets of up to three vectors in `R^3`).

**`NumberTheory` exact integer predicates over `long`**

- `IsDivisibleBy`, `IsPrime` (wheel-of-six trial division with overflow-safe loop bound `i <= value / i`), `AreCoprime`, `GreatestCommonDivisor`, `LeastCommonMultiple` (validated `long.MinValue` rejection at entry; multiply runs in `checked()` so overflow throws `OverflowException` rather than wrapping), `IsPowerOf`, `IsPerfectSquare` (with a successor check skipped when `(sqrt+1)^2` would overflow), `IsCongruent` (canonical-residue form so signed-range straddling inputs do not overflow the subtraction).

**`Geometry3D` 3D primitives + property predicates + containment + distance + intersection + pointcloud**

- Eight primitive `record struct` types under `MathAssertions.Geometry3D`: `Sphere` (with `Volume` / `SurfaceArea`), `AxisAlignedBox` (with `Center`, `Size`, `HalfExtents`, `Volume`), `OrientedBox`, `Ray3D`, `LineSegment3D` (with `Direction`, `Length`), `Triangle3D` (with `Normal` (right-hand-rule unit normal; NaN for degenerate triangles, where `IsDegenerate` is the precondition guard), `Centroid`, `Area`), `Capsule`, `Cylinder` (distinct from `Capsule`; flat caps).
- `Geometry3D.Properties`: `IsDegenerate(Triangle3D)`, `IsCollinear(span)` and `AreCoplanar(span)` over `ReadOnlySpan<Vector3>`. Both `IsCollinear` and `AreCoplanar` scan for the first non-trivial direction or a non-collinear triple respectively, so leading-coincident points do not lock in a degenerate zero direction. `IsCollinear`'s perpendicular-distance test divides by the direction magnitude so the verdict is dimensionally invariant under baseline-length scaling.
- `Geometry3D.Containment`: `Contains(box, point/AABB/sphere)`, `Contains(sphere, point)`, `Contains(OBB, point)` (via inverse-orientation rotation into the box's local frame), `ConvexHullContains(hullVertices, point, tolerance)` over flat triples-of-three CCW-outward face triangles. The face-plane half-space test divides the signed dot value by the normal length so the verdict is invariant to face-area scaling.
- `Geometry3D.Distance`: `point.DistanceFrom(plane/segment/triangle)` per Ericson, *Real-Time Collision Detection*, &sect;&sect;5.1.2 and 5.1.5. Degenerate segments where both endpoints coincide are handled via a bit-magnitude zero check on `|ab|^2` and fall through to a point-to-point distance.
- `Geometry3D.Intersection`: `Intersects(Sphere, Sphere)`, `Intersects(AABB, AABB)`, ray-plane / ray-sphere / ray-triangle (Moller-Trumbore) / ray-AABB (slab test) per Akenine-Moller, Haines, Hoffman, *Real-Time Rendering* 4th ed., &sect;&sect;22.6, 22.7, 22.8. Each ray-intersection has both a boolean shorthand and a `out float t` overload exposing the hit-distance parameter.
- `Geometry3D.Pointcloud`: `cloud.IsBoundedBy(AxisAlignedBox/Sphere)`, `cloud.HasCentroidAt(expected, tolerance)`, `cloud.IsApproximatelyOnPlane(plane, maxResidual)`, `cloud.IsApproximatelyOnSphere(center, radius, maxResidual)`. Empty cloud is vacuously bounded / vacuously on-surface.

**Cross-cutting**

- All tolerance- and sigma-taking methods validate the bound up front so an invalid input throws even when an early-return short-circuit would otherwise skip the inner `MathTolerance` call. Family-wide validation-order pattern across `Sequences.ConvergesTo`, `Sequences.IsBounded`, `Statistics.HasMeanApproximately`, `LinearAlgebra.*`, `NumberTheory.*` (where applicable), and the `Geometry3D` surface.

**TUnit adapter**

The adapter exposes the entire 0.1.0 core surface as fluent extensions; consumers write `await Assert.That(value).Method(...)` and TUnit's `[GenerateAssertion]` source generator emits the assertion-builder plumbing. New files:

- `ScalarAssertions`: `IsApproximatelyEqualTo` / `IsCloseInUlpsTo` / `IsRelativelyAndAbsolutelyCloseTo` / `IsNonNegativeFinite` / `IsProbability` / `IsPercentage` / `HasRoundtripIdentity` for `double` and `float`. (`IsFinite` is left to TUnit's built-in `DoubleAssertionExtensions.IsFinite` / `SingleAssertionExtensions.IsFinite`.)
- `VectorAssertions`: extended to cover `Vector2` / `Vector4` (alongside the 0.0.1 `Vector3` overload) plus `Vector3.HasMagnitudeApproximately` / `IsNormalized`.
- `QuaternionAssertions`: `IsApproximatelyEqualTo`, `IsRotationallyEquivalentTo`, `IsIdentity`, `IsNormalized`.
- `MatrixAssertions` (covers `Matrix4x4`): `IsApproximatelyEqualTo` plus the full `LinearAlgebra` matrix-invariant surface.
- `PlaneAssertions`: component-wise `IsApproximatelyEqualTo` and `IsGeometricallyEquivalentTo`.
- `ComplexAssertions`: `IsApproximatelyEqualTo`.
- `ArrayAssertions`: fluent `double[]` and `float[]` element-wise comparison with the M-4 null-array guard. Operates on arrays rather than `ReadOnlySpan<T>` because TUnit's assertion-builder cannot capture ref-struct values across an `await`.
- `SequencesAssertions`, `StatisticsAssertions`: array-based wrappers for the `Sequences` and `Statistics` surfaces. Generic `T[]` length predicates on `SequencesAssertions`.
- `LinearAlgebraAssertions`: Vector3 pair `IsOrthogonalTo` / `IsParallelTo` and Vector3-array `AreLinearlyIndependent`.
- `NumberTheoryAssertions`: predicate methods on `long`.
- `Geometry3DAssertions`: triangle / point-set property predicates, containment, predicate-style `HasDistanceFrom*`, intersection, and pointcloud aggregates over the `Geometry3D` primitives.

### Changed

- `MathAssertions` core depends on `System.Numerics.Tensors` 10.0.7 (BCL, MIT, no transitive deps on net8/9/10) for the new `ReadOnlyTensorSpan<T>` overload. Both packages remain AOT-compatible, trimmable, reflection-free.

## [0.0.1] - 2026-05-08: skeleton release establishing repository, package identifiers, and quality bar

First public release. Two packages ship together: `MathAssertions` (framework-agnostic core, BCL only) and `MathAssertions.TUnit` (TUnit fluent adapter). .NET 10, AOT-compatible, trimmable, no runtime reflection in the assertion path.

The 0.0.1 scope is intentionally narrow. The release exists to establish the repository, claim the `MathAssertions` and `MathAssertions.TUnit` package identifiers on nuget.org, and lock the API style and quality bar before the wider catalog ships at 0.1.0. Consumers needing the full v0.1.0 surface can install 0.0.1 to lock the dependency relationship and watch the CHANGELOG.

### Added

- `MathTolerance.IsApproximatelyEqual(double, double, double)`: NaN-aware, infinity-aware tolerance comparison. Both NaN equal under tolerance; same-sign infinity equal; opposite-sign infinity not equal; finite values use `Math.Abs(a - b) <= tolerance`. Mirrors TUnit's `IsCloseTo` primitive semantics.
- `MathTolerance.IsApproximatelyEqual(float, float, float)`: same semantics, single-precision signature.
- `MathTolerance.IsApproximatelyEqual(Vector3, Vector3, double)`: component-wise tolerance comparison. Component values widen to `double` before the per-axis comparison so a `double` tolerance is honored at full precision; casting the tolerance down to `float` would discard up to 22 bits of mantissa for tight tolerances such as `1e-9`. The precision-preserving cast is pinned by tests.
- All helpers validate `tolerance` (rejects NaN and negative values via `ArgumentOutOfRangeException`).
- `Vector3.IsApproximatelyEqualTo(expected, tolerance)`: fluent component-wise assertion entry point, generated via TUnit's `[GenerateAssertion]`. Calls `MathTolerance.IsApproximatelyEqual(Vector3, Vector3, double)` internally.

[unreleased]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.8.1...HEAD
[0.8.1]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.8.0...v0.8.1
[0.8.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.5.1...v0.6.0
[0.5.1]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.5.0...v0.5.1
[0.5.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.4.3...v0.5.0
[0.4.3]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.4.2...v0.4.3
[0.4.2]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/JohnVerheij/MathAssertions.TUnit/compare/v0.0.1...v0.1.0
[0.0.1]: https://github.com/JohnVerheij/MathAssertions.TUnit/releases/tag/v0.0.1
