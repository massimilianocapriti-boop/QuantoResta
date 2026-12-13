// swift-tools-version:5.9
// La logica pura dell'app (spec app-iphone-compagna): modello, SMS, stima, busta cifrata,
// codice, archivio e sincronizzazione. Si prova su Linux con `swift test`.
import PackageDescription

let package = Package(
    name: "QuantoRestaCore",
    platforms: [.iOS(.v17), .macOS(.v14)],
    products: [
        .library(name: "QuantoRestaCore", targets: ["QuantoRestaCore"])
    ],
    dependencies: [
        .package(url: "https://github.com/apple/swift-crypto.git", from: "3.0.0")
    ],
    targets: [
        .target(
            name: "QuantoRestaCore",
            dependencies: [.product(name: "Crypto", package: "swift-crypto")]
        ),
        .testTarget(
            name: "QuantoRestaCoreTests",
            dependencies: ["QuantoRestaCore", .product(name: "Crypto", package: "swift-crypto")]
        )
    ]
)
