namespace BMC.M5ToughDemo.Core
{
    /// <summary>
    /// Base class for every screen. Update receives elapsed milliseconds.
    ///
    /// Rendering modes:
    ///  - classic (Layered = false): Draw repaints the whole screen every frame, full flush.
    ///  - layered (Layered = true): DrawStatic paints the unchanging parts once into a cached
    ///    background; every frame App restores only the areas the previous frame touched, calls
    ///    Draw for the moving parts and flushes only the changed rectangles. Call
    ///    InvalidateStatic() whenever the static part has to change (tab switch, new data...).
    /// </summary>
    public abstract class Scene
    {
        /// <summary>Milliseconds since this scene became active.</summary>
        public long Age;

        /// <summary>Set when the cached static layer must be repainted.</summary>
        public bool StaticDirty = true;

        public virtual string Title { get { return "Scene"; } }

        /// <summary>When true, App skips status overlay (full screen animations).</summary>
        public virtual bool FullScreen { get { return false; } }

        /// <summary>Use the static layer + dirty rectangle renderer.</summary>
        public virtual bool Layered { get { return false; } }

        public virtual void Enter() { }

        public virtual void Exit() { }

        public abstract void Update(int dt);

        /// <summary>Paint the parts that do not change every frame (layered scenes only).</summary>
        public virtual void DrawStatic(Gfx g) { }

        public abstract void Draw(Gfx g);

        public void InvalidateStatic() { StaticDirty = true; }

        /// <summary>Scene to return to on back / after a crash.</summary>
        public virtual Scene Parent() { return null; }
    }
}
