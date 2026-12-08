using System.Runtime.CompilerServices;

// Lets the test project call the internal pure helpers (DeduplicateAccountAchievements, Normalize).
[assembly: InternalsVisibleTo("Quarry.Tests")]
