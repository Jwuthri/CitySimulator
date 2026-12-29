# Tidehaven builds

Keep one playable Mac build at `Build/Fusion-Master/Tidehaven.app`. Run
`./Tools/mac.sh build` from this project to update it and `./Tools/mac.sh play`
to launch it. Use that same app for testing, Live Paris and agent mode.

Do not create versioned game folders, backup apps, release ZIPs or copies of
the Unity project for routine changes. Keep only logs, screenshots and test
results in feature folders. If an isolated test really needs a temporary
project, remove its generated files and caches on exit. Preserve source files,
player saves and the main project's Unity cache.
