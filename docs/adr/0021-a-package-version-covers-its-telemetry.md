# 21. A package's version covers its telemetry, not only its public API

Status: Accepted

## Context

GroundWerk.InnerSource's packages take their versions from git tags and follow semantic versioning ([ADR 0009](0009-innersource-packages-and-releases.md)). Until GroundWerk.Telemetry 2.1.0, the rule covered only a package's public API: removing or changing a public member needed a new major version. GroundWerk.Telemetry has one public method and no options, so nearly every change to it changes what it emits instead: the spans, metrics, attributes, resource keys and log fields that services' dashboards, alerts and SLOs query by name. A renamed attribute or a dropped meter breaks those with no compile error, and so can an OpenTelemetry upgrade that the package takes. GroundWerk.Telemetry's CONTRACT.md now lists what it promises, and the rule has to say which changes to those promises a service can take in a minor version.

## Decision

- Semantic versioning covers each package's public API and the telemetry it controls. The rule's text is P9 of each package's CONTRACT.md, beside its project file in GroundWerk.InnerSource, so this record holds why and the contract holds what, and the two can't drift.
- Each version's release notes, in the package's CHANGELOG.md, name every change to its telemetry, and package validation checks its public API against the last release, so a reviewer sees both kinds of change in the PR that makes them.

## Alternatives considered

- Semantic versioning for the public API only, as before. A package like GroundWerk.Telemetry would then ship most breaking changes in minor versions, and a service would find a broken dashboard only after Renovate's PR had merged.
- Stability labels on each span, metric and attribute, as OpenTelemetry's semantic conventions use, with rules for each label. They suit a project with many owners and a long deprecation process, but each label is one more promise to track, and most of what these packages emit is defined by OpenTelemetry's conventions, which already label their own stability.

## Consequences

- An OpenTelemetry upgrade that changes the telemetry is at least a minor version, and one that removes or renames telemetry is a major version, so an upgrade of the OpenTelemetry packages in GroundWerk.InnerSource is read against the contract before it merges.
- A breaking change to the telemetry waits for a major version, after a minor version's release notes have announced it.
- Every package gets a CONTRACT.md and contract tests that hold each promise.
- Telemetry that .NET itself emits through the sources and meters a package turns on stays outside the rule, since it changes with the app's .NET version.
