🛡️ Decal Collider: Advanced Surface Projection and Physics System
Decal Collider is a state-of-the-art Unity component that allows you to project stickers, sprites, 3D text, and custom meshes onto any surface. 
Unlike standard decal systems, it ensures the projected content perfectly wraps around the surface's topology, creating both visual meshes and matching physics colliders.

🚀 Key Features
- Dual Projection Modes:
- Grid Projection: Optimized for standard decal effects, blood splats, and simple textures.
- Mesh Projection: Used for wrapping Sprites, TextMeshPro text, or complex 3D models onto uneven surfaces.
- Smart Physics (MeshCollider): Instantly generates a physics collider that perfectly matches the visual decal and surface contours.
- Alpha Masking: Automatically detects transparent regions in the texture and clips the physical collider accordingly to create accurate collision holes.
- Live Link System: Real-time updates! It monitors changes in Sprite animations or TextMeshPro strings and updates the decal instantly.
- Dynamic LOD System: Automatically reduces mesh density based on the distance from the camera to maintain peak performance.
- Advanced API: Provides full control for creating decals, changing colors, and analyzing performance at runtime.

📖 How to Use

1. Basic Usage (Grid Mode)
- Add the Decal Collider component to an empty GameObject.
- Add a MeshRenderer and assign your decal material.
- Use the scene handles (yellow box) to define the projection area and direction.
- Adjust the Grid Resolution to balance quality and performance.

2. Sprite and Text Projection (Mesh Mode)
- Select an object in your scene that contains a SpriteRenderer or TextMeshPro component.
- Add the Decal Collider component; the system will automatically switch to Mesh Projection mode.
- Move the object near a surface to see the projection happen instantly.
- For animated content, enable "Update Collider" in the Live Link section if real-time physics updates are required.

🛠 Technical Tools and Profiler
The system includes a built-in profiler to help optimize your project's performance:
- Triangle Count: Monitor the polygon load of both visual and collider meshes.
- Build Time: View the decal generation time in milliseconds.
- Memory Usage: Track memory footprint (KB) to ensure efficient resource management.
- Scene Tools: Intuitive handles for resizing, rotating, and controlling projection depth.

⚠️ Requirements

- Unity: 2021.3 LTS or newer (fully compatible with Unity 6).
- Render Pipelines: Supports Built‑in, URP, and HDRP.
- TextMeshPro: Required for text projection features.

🆘 Support and Documentation
For more information, visit the official documentation at occlusionn.gitbook.io/docs or get support through our Discord channel. 
The package includes example scenes and ready-to-use drag-and-drop scripts (such as DecalDragManager.cs).

If you enjoy Decal Collider, please support us by leaving a review on the Unity Asset Store!