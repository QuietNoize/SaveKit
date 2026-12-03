using System.Runtime.CompilerServices;

// Lets the test assemblies reach SaveKit's internal types without making them public.
[assembly: InternalsVisibleTo("QuietNoize.SaveKit.Tests.Runtime")]
[assembly: InternalsVisibleTo("QuietNoize.SaveKit.Tests.Editor")]
