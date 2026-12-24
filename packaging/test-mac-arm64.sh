#!/bin/bash
set -euo pipefail
sw_vers
uname -m
test "$(uname -m)" = arm64
work="$(mktemp -d)"
ditto -x -k "$1" "$work"
app="$work/Zf Recipe Studio.app"
binary="$app/Contents/MacOS/ZfRecipe"
lipo "$binary" -verify_arch arm64
lipo "$app/Contents/MacOS/dcraw_emu" -verify_arch arm64
test -x "$app/Contents/MacOS/dcraw_emu"
codesign --verify --deep --strict --verbose=2 "$app"
if [[ "${DISTRIBUTION:-false}" == true ]]; then
  xcrun stapler validate "$app"
  spctl --assess --type execute --verbose=4 "$app"
  syspolicy_check distribution "$app"
fi
open -n "$app"
# Launch Services can return success even when an app crashes during initialization.
# Look for a normal, visible window owned by the exact bundle we just extracted.
swift - "$app" <<'SWIFT'
import AppKit
import CoreGraphics
import Foundation

let bundle = URL(fileURLWithPath: CommandLine.arguments[1]).resolvingSymlinksInPath().standardizedFileURL
for _ in 0..<45 {
    let processes = NSRunningApplication.runningApplications(withBundleIdentifier: "studio.zfrecipe.desktop")
    let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
    for process in processes where process.bundleURL?.resolvingSymlinksInPath().standardizedFileURL.path == bundle.path {
        if windows.contains(where: { window in
            guard let bounds = window[kCGWindowBounds as String] as? [String: Double] else { return false }
            return window[kCGWindowOwnerPID as String] as? Int32 == process.processIdentifier
                && window[kCGWindowLayer as String] as? Int == 0
                && (bounds["Width"] ?? 0) >= 300 && (bounds["Height"] ?? 0) >= 200
        }) {
            print("App window visible (PID \(process.processIdentifier)).")
            process.terminate()
            exit(0)
        }
    }
    RunLoop.current.run(until: Date(timeIntervalSinceNow: 1))
}
fatalError("Launch Services did not open a visible Zf Recipe Studio window.")
SWIFT
