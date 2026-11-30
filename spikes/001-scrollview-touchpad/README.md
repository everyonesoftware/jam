# ScrollView Touchpad Lab

This standalone WinUI x64 test isolates two stock `ScrollView` controls: a vertical page and a horizontal shelf. It uses the same WinUI package version as Music but does not reference Music, `windows-common`, or any native pointer hooks. The offset readout observes stock scrolling; it does not correct motion.

Unzip the entire app and run `ScrollViewLab.exe`. Start over an album card, not the scrollbar. Start vertically, pause, then try moving sideways without lifting. Shelf X should not move. Lift and reverse the experiment; Page Y should not move. Repeat with shelf-to-page vertical chaining set to Auto and Never, and use Rails enabled as a comparison. Center offsets returns both controls to a point away from the leading edges; wait for the offsets to settle before testing. If vertical scrolling is blocked over the cards, that configuration is not a fix, even if X stays still.

Build on Windows with `dotnet publish ScrollViewLab.csproj -c Release -o out`. The optional `--smoke` mode feeds synthetic wheel deltas to the same routing function used for real events and verifies that the live controls move on the intended axes. It writes `scrollview-smoke.txt` to the current working directory, then exits. It does not exercise hardware event delivery.

Compare the three **Mouse-wheel mode** settings with Rails enabled: **Velocity** feeds explicitly routed mouse-wheel deltas to WinUI's `AddScrollVelocity`, **Immediate** routes the same input but jumps the offset, and **Native** leaves wheel input to WinUI. In both explicit modes, plain wheel should move only Page Y and Shift+wheel over an album card should move only Shelf X. Check both touchpad directions again in Velocity mode. The lab no longer hooks native wheel messages.
