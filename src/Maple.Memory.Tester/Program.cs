using Maple.Memory;
using Maple.Memory.Execution;

Console.WriteLine($"Maple.Memory version: {typeof(MemoryAccessor).Assembly.GetName().Version}");
Console.WriteLine($"Maple.Memory.Execution version: {typeof(ShellcodeFactory).Assembly.GetName().Version}");
Console.WriteLine("OK");
