namespace Bruinet.Maui.Containers;

/// <summary>
/// A container that comes and goes during a test, such as a drawer or sheet shown over the app.
/// It is found from the app root and never cached, so a closed one does not read as present.
/// </summary>
/// <typeparam name="TParent">The scope that raises it, usually the app root.</typeparam>
/// <typeparam name="TSelf">The container type itself (self-referencing for fluent returns).</typeparam>
public abstract class TransientContainerObjectBase<TParent, TSelf> : ContainerObjectBase<TParent, TSelf>
    where TParent : IMauiScope<TParent>
    where TSelf : TransientContainerObjectBase<TParent, TSelf>
{
    /// <summary>Creates a transient container that the given scope raises.</summary>
    /// <param name="parentScope">The scope that raises it.</param>
    /// <param name="locator">How the container's root is found.</param>
    protected TransientContainerObjectBase(IMauiScope<TParent> parentScope, Locator locator)
        : base(parentScope, locator)
    {
    }

    /// <summary>Creates a transient container using the scope's default locator strategy.</summary>
    /// <param name="parentScope">The scope that raises it.</param>
    /// <param name="locatorValue">The AutomationId of the container's root.</param>
    protected TransientContainerObjectBase(IMauiScope<TParent> parentScope, string locatorValue)
        : base(parentScope, locatorValue)
    {
    }

    /// <inheritdoc />
    protected sealed override bool CacheContainerRoot => false;
}
