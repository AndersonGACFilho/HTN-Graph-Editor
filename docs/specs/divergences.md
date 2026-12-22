# Divergences from the executable spec

Every row is a deliberate difference between the plugin and the executable spec (the Python
planner of htn-morl-agent). A row is added by the pull request that implements the divergence.

IDs are `D-<track><n>-<k>`: track `C` for the C# plugin (Unity and Godot) or `U` for the Unreal
port; `<n>` is the ordinal of the spec in that track (`C1` is #7, `C2` is #8, ..., `C24` is #59;
`U1` is #56, `U4` is #60, see #5 for the full `U` table); `<k>` numbers the divergences within
that spec, starting at 1. The issue that introduces a divergence assigns its ID; IDs are never
renumbered or reused. A divergence that applies to both tracks is listed once, under the track
that introduced it.

| ID | Area | Spec behavior | Plugin behavior | Reason | Issue |
|---|---|---|---|---|---|
