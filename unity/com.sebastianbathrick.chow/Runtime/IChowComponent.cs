namespace Chow.Unity
{
    /// <summary>
    /// A component that Chow scripts can be given. Implement it on a component of your own, or on a
    /// wrapper around one of Unity's that can't be enabled or disabled, such as a Rigidbody.
    /// </summary>
    public interface IChowComponent
    {
        /// <summary>The marker of the GameObject this component is on.</summary>
        ChowGameObject GameObject { get; }

        /// <summary>The tag of the GameObject this component is on.</summary>
        string Tag { get; }
    }
}
