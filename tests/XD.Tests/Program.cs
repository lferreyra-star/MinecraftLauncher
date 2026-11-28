namespace XdLauncher.Tests;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var tests = new (string Name, Action Run)[]
        {
            ("Result transporta éxito y error", CoreTests.ResultCarriesSuccessAndFailure),
            ("Redacción de credenciales", CoreTests.RedactorRemovesCredentials),
            ("Contenedor: ciclos de vida e inyección", CoreTests.ContainerHonorsLifetimesAndInjection),
            ("Contenedor: dependencias circulares", CoreTests.ContainerDetectsCircularDependencies),
            ("JSON atómico y corrupto", CoreTests.JsonStoreWritesAtomicallyAndRejectsCorruption),
            ("DPAPI cifrado y descifrado", CoreTests.DpapiRoundTripProtectsText),
            ("Migración v3 → v5 preservando datos", MigrationTests.MigratesV3PreservingUnknownFieldsAndOriginals),
            ("Migración idempotente", MigrationTests.SecondRunIsIdempotent),
            ("Migración con JSON corrupto", MigrationTests.CorruptSettingsAreLeftUntouched),
            ("Migración no degrada esquema futuro", MigrationTests.NewerSchemaIsNotDowngraded)
        };

        var filter = args.Length > 0 ? args[0] : null;
        var failures = 0;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("XD Core 2.0 — pruebas automatizadas");
        Console.WriteLine("===================================");

        foreach (var test in tests)
        {
            if (filter is not null &&
                !test.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                await Task.Run(test.Run);
                Console.WriteLine($"[OK]   {test.Name}");
            }
            catch (Exception exception)
            {
                failures++;
                Console.WriteLine($"[FAIL] {test.Name}");
                Console.WriteLine("       " + exception.Message);
            }
        }

        Console.WriteLine("===================================");
        Console.WriteLine(failures == 0 ? "RESULTADO: correcto" : $"RESULTADO: {failures} fallo(s)");
        return failures == 0 ? 0 : 1;
    }
}
