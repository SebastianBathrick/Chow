namespace Chow.Unity
{
    /// <summary>
    /// An <see cref="IChowComponent"/> that can be enabled and disabled. It goes by what the component
    /// can do, not by Unity's class hierarchy: a wrapper around a Collider or a Renderer qualifies,
    /// though neither derives from Unity's Behaviour.
    /// </summary>
    public interface IChowBehaviour : IChowComponent
    {
        /// <summary>Whether the component is enabled.</summary>
        bool Enabled { get; set; }

        /// <summary>Whether the component is enabled and its GameObject is active in the scene.</summary>
        bool IsActiveAndEnabled { get; }
    }
}
