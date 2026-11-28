namespace XdLauncher.Core;

public enum ServiceLifetime
{
    Singleton,
    Transient
}

public interface IServiceContainer : IDisposable
{
    void Register<TService>(Func<IServiceContainer, object> factory, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : class;

    void Register<TService, TImplementation>(ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : class
        where TImplementation : class, TService;

    void RegisterInstance<TService>(TService instance) where TService : class;

    TService Resolve<TService>() where TService : class;

    object Resolve(Type serviceType);

    bool TryResolve<TService>(out TService? service) where TService : class;

    bool IsRegistered<TService>() where TService : class;

    bool IsRegistered(Type serviceType);
}
