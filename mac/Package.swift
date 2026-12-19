// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "ShowMe",
    platforms: [.macOS(.v13)],
    products: [
        .executable(name: "ShowMe", targets: ["ShowMe"]),
        .library(name: "ShowMeCore", targets: ["ShowMeCore"]),
    ],
    targets: [
        // Pure logic: prompts, answer reading, safety checks, words. No screen, no permissions.
        .target(name: "ShowMeCore", path: "Sources/ShowMeCore"),
        // The app: bar, marker, eyes (Accessibility + screen picture), hands (CGEvent), voice.
        .executableTarget(name: "ShowMe", dependencies: ["ShowMeCore"], path: "Sources/ShowMe"),
        .testTarget(name: "ShowMeCoreTests", dependencies: ["ShowMeCore"], path: "Tests/ShowMeCoreTests"),
    ]
)
