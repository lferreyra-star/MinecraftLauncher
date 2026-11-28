using System.Reflection;
using XdLauncher.Core;

namespace XdLauncher.Infrastructure;

public sealed class ServiceContainer : IServiceContainer
{
    private sealed record Registration(Func<IServiceContainer, object> Factory, ServiceLifetime Lifetime, object? Instance);

    private readonly object _gate = new();
    private readonly Dictionary<Type, Registration> _registrations = [];
    private readonly List<IDisposable> _disposables = [];
    private readonly ThreadLocal<Stack<Type>> _resolutionStack = new(() => new());
    private bool _disposed;

    public void Register<TService>(Func<IServiceContainer, object> factory, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        lock (_gate)
        {
            ThrowIfDisposed();
            _registrations[typeof(TService)] = new Registration(_ => factory(this), lifetime, null);
        }
    }

    public void Register<TService, TImplementation>(ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : class
        where TImplementation : class, TService
        => Register<TService>(_ => CreateWithInjection(typeof(TImplementation)), lifetime);

    public void RegisterInstance<TService>(TService instance) where TService : class
    {
        ArgumentNullException.ThrowIfNull(instance);
        lock (_gate)
        {
            ThrowIfDisposed();
            _registrations[typeof(TService)] = new Registration(_ => instance, ServiceLifetime.Singleton, instance);
        }
    }

    public TService Resolve<TService>() where TService : class => (TService)Resolve(typeof(TService));

    public object Resolve(Type serviceType)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        lock (_gate)
        {
            ThrowIfDisposed();
            if (!_registrations.TryGetValue(serviceType, out var registration))
                throw new InvalidOperationException($"Servicio no registrado: {serviceType.FullName}");

            var stack = _resolutionStack.Value!;
            if (stack.Contains(serviceType))
                throw new InvalidOperationException("Dependencia circular detectada: " +
                    string.Join(" → ", stack.Reverse().Append(serviceType).Select(type => type.Name)));

            if (registration.Lifetime == ServiceLifetime.Singleton && registration.Instance is not null)
                return registration.Instance;

            stack.Push(serviceType);
            try
            {
                var instance = registration.Factory(this);
                if (!serviceType.IsInstanceOfType(instance))
                    throw new InvalidOperationException($"El servicio {serviceType.FullName} devolvió {instance.GetType().FullName}.");

                if (registration.Lifetime == ServiceLifetime.Singleton)
                {
                    _registrations[serviceType] = registration with { Instance = instance };
                    if (instance is IDisposable disposable)
                        _disposables.Add(disposable);
                }

                return instance;
            }
            finally
            {
                stack.Pop();
            }
        }
    }

    public bool TryResolve<TService>(out TService? service) where TService : class
    {
        lock (_gate)
        {
            if (_disposed || !_registrations.ContainsKey(typeof(TService)))
            {
                service = null;
                return false;
            }
        }

        service = Resolve<TService>();
        return true;
    }

    public bool IsRegistered<TService>() where TService : class => IsRegistered(typeof(TService));

    public bool IsRegistered(Type serviceType)
    {
        lock (_gate)
            return !_disposed && _registrations.ContainsKey(serviceType);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ServiceContainer));
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            for (var index = _disposables.Count - 1; index >= 0; index--)
            {
                try
                {
                    _disposables[index].Dispose();
                }
                catch
                {
                }
            }
            _disposables.Clear();
            _registrations.Clear();
        }
    }

    private object CreateWithInjection(Type implementation)
    {
        var constructors = implementation
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(constructor => constructor.GetParameters().Length);

        foreach (var constructor in constructors)
        {
            var parameters = constructor.GetParameters();
            if (parameters.Length == 0)
                return constructor.Invoke(null);

            var arguments = new object[parameters.Length];
            var resolved = true;
            for (var index = 0; index < parameters.Length; index++)
            {
                var parameterType = parameters[index].ParameterType;
                if (!IsRegistered(parameterType))
                {
                    resolved = false;
                    break;
                }
                arguments[index] = Resolve(parameterType);
            }

            if (resolved)
                return constructor.Invoke(arguments);
        }

        throw new InvalidOperationException($"No se pudo construir {implementation.FullName} con los servicios registrados.");
    }
}
