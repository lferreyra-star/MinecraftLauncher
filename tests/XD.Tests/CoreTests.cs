using XdLauncher.Core;
using XdLauncher.Infrastructure;

namespace XdLauncher.Tests;

public static class CoreTests
{
    public static void ResultCarriesSuccessAndFailure()
    {
        Result<int> ok = 42;
        Check.True(ok.IsSuccess, "Un valor debe dar éxito.");
        Check.Equal(42, ok.Value, "El valor debe conservarse.");
        Check.Equal(43, ok.Map(value => value + 1).Value, "Map debe transformar el valor.");

        Result<int> failed = AppError.From(ErrorCode.Integrity, "hash inválido");
        Check.True(failed.IsFailure, "Un error debe dar fallo.");
        Check.Equal(ErrorCode.Integrity, failed.Error.Code, "El código de error debe conservarse.");
        Check.Equal(7, failed.ValueOr(7), "ValueOr debe devolver el valor alternativo.");
    }

    public static void RedactorRemovesCredentials()
    {
        var text = "Bearer abc.def-ghi eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.sig " +
                   "refresh_token=SECRETO&auth_session=OTRO";
        var result = SecretRedactor.Scrub(text);
        Check.True(!result.Contains("SECRETO"), "El refresh token debe redactarse.");
        Check.True(!result.Contains("OTRO"), "La sesión debe redactarse.");
        Check.True(!result.Contains("eyJhbGciOi"), "El JWT debe redactarse.");
        Check.True(!result.Contains("abc.def-ghi"), "El Bearer debe redactarse.");

        var fields = SecretRedactor.ScrubFields(new Dictionary<string, object?> { ["access_token"] = "abc" });
        Check.Equal("<redacted>", fields["access_token"] as string, "Los campos también deben redactarse.");
    }

    public static void ContainerHonorsLifetimesAndInjection()
    {
        using var container = new ServiceContainer();
        container.RegisterInstance<IClock>(new SystemClock());
        container.Register<SingletonMarker>(_ => new SingletonMarker(Guid.NewGuid()), ServiceLifetime.Singleton);
        container.Register<DisposableService>(_ => new DisposableService(), ServiceLifetime.Singleton);
        container.Register<Consumer, Consumer>();

        var first = container.Resolve<SingletonMarker>().Value;
        var second = container.Resolve<SingletonMarker>().Value;
        Check.Equal(first, second, "Un singleton debe devolver la misma instancia.");

        var consumer = container.Resolve<Consumer>();
        Check.True(consumer.Clock is not null, "El constructor debe recibir IClock.");
        Check.True(consumer.Service is not null, "El constructor debe recibir DisposableService.");
    }

    public static void ContainerDetectsCircularDependencies()
    {
        using var container = new ServiceContainer();
        container.Register<First, First>();
        container.Register<Second, Second>();
        var exception = Check.Throws<InvalidOperationException>(() => container.Resolve<First>(),
            "Se esperaba detectar dependencia circular.");
        Check.Contains(exception.Message, "circular", "El mensaje debe indicar dependencia circular.");
    }

    public static void JsonStoreWritesAtomicallyAndRejectsCorruption()
    {
        var directory = Path.Combine(Path.GetTempPath(), "xd-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "sample.json");
            var store = new JsonFileStore();
            Check.False(store.TryRead<Sample>(path, out _), "Un archivo inexistente no debe leerse.");
            store.Write(path, new Sample { Name = "XD" });
            Check.True(store.TryRead<Sample>(path, out var value) && value!.Name == "XD", "Debe persistir el JSON.");
            Check.False(File.Exists(path + ".tmp"), "No debe quedar un archivo temporal.");
            File.WriteAllText(path, "{ no es json");
            Check.False(store.TryRead<Sample>(path, out _), "Un JSON corrupto no debe devolver datos.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    public static void DpapiRoundTripProtectsText()
    {
        var store = new DpapiSecureStore();
        var protectedText = store.ProtectText("token-super-secreto");
        Check.True(!protectedText.Contains("secreto"), "DPAPI no debe dejar texto plano.");
        Check.Equal("token-super-secreto", store.UnprotectText(protectedText), "DPAPI debe descifrar el texto.");
    }

    private sealed class Sample
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed record SingletonMarker(Guid Value);

    private sealed class DisposableService : IDisposable
    {
        public bool Disposed { get; private set; }
        public void Dispose() => Disposed = true;
    }

    private sealed class Consumer(IClock clock, DisposableService service)
    {
        public IClock Clock { get; } = clock;
        public DisposableService Service { get; } = service;
    }

    private sealed class First(Second second)
    {
        public Second Dependency { get; } = second;
    }

    private sealed class Second(First first)
    {
        public First Dependency { get; } = first;
    }
}
