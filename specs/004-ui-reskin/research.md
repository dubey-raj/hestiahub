# Research: Smart Society UI Reskin

## Template adoption strategy

**Decision**: Adopt the downloaded template as a visual and pattern reference, while retaining
the existing React/Material UI runtime and feature modules.

**Rationale**: The template provides the requested cohesive shell, sidebar, header, forms,
cards, tables, states, and responsive patterns. Replacing the entire component stack and adding a
new router would increase regression risk without delivering a user-facing requirement.

**Alternatives considered**: Full migration to the template's Tailwind/Base UI/router stack was
rejected because it would duplicate the frontend architecture and risk changing session,
navigation, form, and role behavior.

## Navigation architecture

**Decision**: Keep the current state/session orchestration and build a reusable authenticated
shell whose navigation items are derived from the existing signed role information.

**Rationale**: The current role matrix is already working. The reskin can change tabs into a
sidebar/header pattern without changing the selected-society or role sources.

**Alternatives considered**: Route-per-screen migration would improve deep linking but is not
needed by the specification and would expand scope.

## Theme and brand mapping

**Decision**: Preserve Smart Society's identity with a Smart Society green brand scale while
adapting the template's neutral surfaces, typography hierarchy, spacing, card radii, restrained
shadows, and status colors.

**Rationale**: This captures the template's professional density without making the product look
like an unmodified demo. It also preserves user familiarity and existing light/dark identity.

**Alternatives considered**: Copying the template's blue brand exactly was rejected because it
would discard existing product identity.

## Typography and assets

**Decision**: Do not depend on a remote web font or template banner. Use the existing local/system
font stack with typography scales and weights modeled on the reference.

**Rationale**: Existing screens must remain usable offline/inside restricted environments, and a
remote font import is unnecessary for the visual reskin.

**Alternatives considered**: Adding an external font package was rejected pending an explicit
dependency decision and because the existing stack has no typography dependency.

## Reusable component boundary

**Decision**: Create only reusable shell and presentation primitives that are repeated across
multiple existing screens: header, sidebar, page header, card/section, data-state wrappers,
table frame, form/action grouping, and status/badge patterns.

**Rationale**: This provides consistency without moving feature-specific behavior into generic
components or duplicating the large template.

**Alternatives considered**: Copying the whole template was rejected as unnecessary scope and
would import demo routes, sample data, localization, charts, and many unrelated dependencies.

## Existing forms and financial actions

**Decision**: Preserve current controlled form state, request payload construction,
confirmation decisions, idempotency submission behavior, and result parsing. Change only layout,
labels presentation, grouping, controls' visual props, and state styling.

**Rationale**: Financial and identity workflows are high-risk areas governed by the constitution.

**Alternatives considered**: Replacing forms with a new form library was rejected because it
would change validation and submission integration without a user requirement.

## Tables and records

**Decision**: Keep current data queries and pagination while standardizing table containers,
headers, row density, status treatment, row actions, empty states, and contained horizontal
scroll. Do not introduce a chart/table library solely for the reskin.

**Rationale**: Existing tables already expose the required data. A table-library migration would
be an unrelated functional rewrite.

**Alternatives considered**: Migrating all tables to a new table package was rejected because the
feature needs visual consistency, not a new data model.

## Accessibility and responsive behavior

**Decision**: Retain semantic forms and Material UI control behavior, verify keyboard/focus/labels,
add a collapsible mobile workspace navigation pattern, and use contained scrolling for wide
tables.

**Rationale**: The template demonstrates these interaction patterns, and the existing frontend
already uses accessible controls that should be preserved.

**Alternatives considered**: Hiding tables or replacing them with mobile cards was deferred
unless a specific screen cannot be made usable with existing data fields.

## Licensing

**Decision**: Treat the downloaded template's MIT terms as authoritative. Preserve the copyright
and permission notice for any copied source or substantially adapted source component, and do not
reuse branding/demo assets that lack a clear need.

**Rationale**: The repository includes a MIT license permitting use and modification, subject to
including the notice in substantial copies.

**Alternatives considered**: Treating the template as design inspiration only would avoid source
reuse, but selective adaptation of its components is permitted and more efficient when the notice
is retained.

## Validation strategy

**Decision**: Use the existing build/diagnostics plus a documented screen-and-role comparison
matrix. No tests are added.

**Rationale**: The constitution explicitly defers test creation, while this feature's main risk is
visual/interaction regression.

**Alternatives considered**: Screenshot automation and new unit tests were deferred because they
would require new tooling and test scope not approved by the constitution.

## Production import boundary verification

**Decision**: `front-end/ui-template/` remains a reference directory only. Production code must
not import from it, and template-only runtime libraries must not be added to the production
`front-end/package.json`.

**Verified baseline (2026-12-09)**:

- No imports of `ui-template`, `tailwindcss`, `@base-ui`, `react-router`, or `apexcharts` exist in
  `front-end/src/`.
- Those dependencies occur only in `front-end/ui-template/package.json` and its lockfile.
- Template demo pages, demo routes, ecommerce data, charts, maps, localization, calendars, social
  sign-in, and unrelated sample applications are explicitly excluded.
- Selective source adaptation must be copied or represented in the Smart Society runtime and must
  comply with `front-end/THIRD_PARTY_NOTICES.md`.

**Prohibited examples**:

- Adding `../ui-template/...` imports to production source.
- Repointing the Vite entry to the template application.
- Adding template-only packages to `front-end/package.json` without a separate approved decision.
