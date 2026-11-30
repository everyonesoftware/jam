# ScrollView Touchpad Lab

This standalone WinUI x64 test isolates two stock `ScrollView` controls: a vertical page and a horizontal shelf. It uses the same WinUI package version as Music but does not reference Music, `windows-common`, or any native pointer hooks. The offset readout observes stock scrolling; it does not correct motion.

Unzip the entire app and run `ScrollViewLab.exe`. Start over an album card, not the scrollbar. Start vertically, pause, then try moving sideways without lifting. Shelf X should not move. Lift and reverse the experiment; Page Y should not move. Repeat with shelf-to-page vertical chaining set to Auto and Never, and use Rails enabled as a comparison. Center offsets returns both controls to a point away from the leading edges; wait for the offsets to settle before testing. If vertical scrolling is blocked over the cards, that configuration is not a fix, even if X stays still.

Build on Windows with `dotnet publish ScrollViewLab.csproj -c Release -o out`. The optional `--smoke` mode verifies both scrollers have a nonzero extent and reach known offsets, writes `scrollview-smoke.txt` to the current working directory, then exits. It does not synthesize a touchpad gesture.

The Hybrid Wheel build lets native WinUI handle plain wheel and touchpad scrolling. With **Shift+wheel over cards scrolls the shelf** checked, test a plain wheel turn and confirm only Page Y moves; then hold Shift and check that only Shelf X moves and that the **shifted to shelf** count increases. Uncheck to compare stock behavior. Repeat both touchpad directions with the shortcut enabled. If Page Y also moves on Shift+wheel, the routed handler did not prevent native page scrolling, even if the counter increases.
