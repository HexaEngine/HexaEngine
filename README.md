# HexaEngine

<p align="center">
  <img width="300" height="300" src="https://raw.githubusercontent.com/JunaMeinhold/HexaEngine/master/icon.png">
</p>

A work in progress Game Engine written in C#, aiming for high performance and cross-platform compatibility (currently only Windows). It incorporates SIMD optimizations and multithreading throughout. The engine adopts an ECS-like approach but with unique twists to enhance flexibility and performance.

## Community
- Discord: [https://discord.gg/VawN5d8HMh](https://discord.gg/VawN5d8HMh)

## Sub-Projects/Modules
- [Hexa.NET.DebugDraw](https://github.com/HexaEngine/Hexa.NET.DebugDraw) A library for drawing basic 3D shapes in immediate-mode.
- [Hexa.NET.Math](https://github.com/HexaEngine/Hexa.NET.Math) A math library for Game Engines (Vector math to Sky models).
- [Hexa.NET.Utilities](https://github.com/HexaEngine/Hexa.NET.Utilities) A utility library for working with unmanaged memory and more.

## Build
- .NET SDK 9.0+ (some sub-projects target .NET 10.0)

### Platforms
| OS       | Supported          |
| -------- | ------------------ |
| Windows (10 & 11)  | ✅ |
| Linux    | 🚧 |
| Android  | 🚧 |
| macOS    | 🚧 |

### Graphics Backends
| API      | Supported          |
| -------- | ------------------ |
| D3D11    | ✅ |
| D3D12    | 🚧 |
| Vulkan   | 🚧 |
| OpenGL   | ❌ | 

(For more info on OpenGL, see [#81](https://github.com/HexaEngine/HexaEngine/issues/81))

### Audio Backends
| API          | Supported          |
| ------------ | ------------------ |
| MiniAudio    | ✅ |
| OpenAL Soft  | 🚧 (legacy, not wired into the engine) |
| XAudio2      | 🚧 (legacy, not wired into the engine) |

# Features

## Integrated Level Editor
- Project Management
- Package Manager
- Plugin System
- Advanced and flexible asset import pipeline supporting async
- LOD Generator (Fast Quadric Mesh Simplification)
- Git Integration
- Performance Profiler (WIP)
- Integrated text editor
- Integrated image editor
- Node-based material editor
- Intuitive terrain editor with procedural generation
- Undo/Redo history system
- And much more...

## Physics (PhysX 5.3.1)
- Colliders:
  - Box
  - Capsule
  - Convex Mesh
  - Mesh
  - Plane
  - Sphere
  - Terrain
- Rigid Bodies (Static, Dynamic, Kinematic)
- Character Controllers:
  - Capsule
  - Box
- Joints:
  - Ball
  - D6
  - Distance
  - Fixed
  - Hinge
  - Slider

## Engine Architecture
- ECS-like Scene Architecture with support for data-driven and non-data-driven execution
- Multi-threaded scene updates (Rendering and Scene ticks run in parallel for maximum performance)
- Thread-Safe Resource Management via Factories with automatic cleanup
- Abstraction layer for various Graphics and Audio APIs like D3D11, D3D12, Vulkan, and MiniAudio
- Asynchronous loading for meshes and more
- Thread-safe caches with lazy disk writing

## Scripting with C#
- Unity-like Coroutines with reusable coroutines
- Job-System with reusable jobs
- Multithreaded script execution (coming soon)
- Order of execution via DAG and Priorities (coming soon)
- Scene-independent Global Scripts
- Scene Queries for fast accessing a specific GameObject or Component depending on user-defined filters via events
- Easy integration of editor variables using the [EditorProperty] Attribute
- Unity-like Input System (offers maximum flexibility)

## Animation
- Skeletal animation with an Animator component
- Unity-like Animator State Machine (states, transitions, conditions, and parameters)
- Sprite animation via a dedicated Sprite Animator

## AI & Navigation
- A* pathfinding
- Navigation mesh generation and querying

## Networking
- Client/Server architecture with a custom binary protocol (HexaProto)
- Handshake, heartbeat, rate limiting, and error/disconnect handling built into the protocol
- Pluggable network entities for syncing game objects

## Security
- Credential storage (username/password, tokens, X.509 certificates) with encrypted containers
- Password hashing and general-purpose cipher/hashing helpers

## Post-Processing Volumes
- Volume system for spatially blending scene/post-processing settings (e.g. local fog, lighting overrides)

## Rendering
- Physically based Rendering (Roughness, Metallic, Reflectance, AO Workflow)
- SDR (Gamma 2.2 Rec. 709) and HDR10 (SMPTE ST 2084 Rec. 2020) support with automatic switching.
- Skinned Mesh Rendering
- Multi-Layered Terrain rendering with optional GPU Tessellation
- Sprite rendering with batching and texture atlases
- Decal rendering (XY, YZ, and XZ projection)
- Level of detail (LOD) system with distance-based fading between LOD groups
- Octree and BVH based spatial acceleration for culling and raycasting
- Virtual Texturing with tile caching
- IBL/cubemap baking for reflection probes
- GPU Particle Systems:
  - Render over thousands particles without performance impact
- Lighting:
  - Ambient Lights
  - Directional Lights
  - Point Lights
  - Spotlights
  - Global Illumination over IBL importance sampling, Screen Space Global Illumination (SSGI), and Voxel Global Illumination (VXGI, WIP)
- Skybox Models:
  - Environment Texture
  - Hosek Wilkie
  - Preetham
  - Custom Sky
- Shadow Mapping:
  - Perspective Shadow Mapping (PSM)
  - Omni Directional Shadow Mapping (OSM)
  - Dual Parabolic Shadow Mapping (DPSM)
  - Cascaded Shadow Mapping (CSM)
  - A Shadow Atlas for OSM DPSM and PSM
  - Percent Closer Filter, Variance Shadow Mapping, and more
- Hybrid renderer (Clustered Forward and Clustered Deferred)
- Many post-processing effects, including:
  - Depth of Field, Screen Space Reflections (SSR/DDASSR), Auto Exposure, Bloom, Motion Blur
  - Tonemapping, Color Grading, User LUT support
  - FXAA and TAA anti-aliasing
  - Chromatic Aberration, Vignette, Film Grain, Lens Flare
  - Volumetric Lighting, Volumetric Scattering, and Volumetric Clouds
  - Fog
- Ambient Occlusion (SSAO, HBAO+, Bent Normals, GTAO (WIP), and ASSAO (WIP))
- Frustum and Occlusion Culling (GPU based)

## UI System (WIP)
- XAML Support
- Routed events
- Automatic layouting
- Controls:
  - Button, TextBox, Image, Grid, StackPanel

## Audio System
- Powered by MiniAudio
- Playback of common audio formats (via MiniAudio decoders)
- 3D-Spatial audio processing
- Listeners
- Emitters
- Buffer and scripting support for audio playback

## Standalone Tools
- HexaAssetTool: command-line asset conversion/processing tool
- Crash Reporter: separate crash-reporting companion app

## Screenshots
![image](https://github.com/user-attachments/assets/81428c20-44c6-4fcd-bd4a-b861cecf9851)

# Credits
- [imgui](https://github.com/ocornut/imgui)
- [ImGuizmo](https://github.com/CedricGuillemet/ImGuizmo)
- [imnodes](https://github.com/Nelarius/imnodes)
- [implot](https://github.com/epezent/implot)
- [Silk.NET](https://github.com/dotnet/Silk.NET)
- [K4os.Compression.LZ4](https://github.com/MiloszKrajewski/K4os.Compression.LZ4)
- [Newtonsoft.Json](https://www.newtonsoft.com/json)
- [libgit2sharp](https://github.com/libgit2/libgit2sharp/)
- [Hardware.Info](https://github.com/Jinjinov/Hardware.Info)
- [MagicPhysX](https://github.com/Cysharp/MagicPhysX)
- [octokit.net](https://github.com/octokit/octokit.net)
- [YamlDotNet](https://github.com/aaubry/YamlDotNet)
- [commandline](https://github.com/commandlineparser/commandline)
