// CA1873 fires on any non-literal expression passed to log methods (property accesses, method calls).
// All log arguments in this project are lightweight values — suppression is intentional.
using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Performance", "CA1873",
    Justification = "All logging arguments in this project are lightweight (int/Guid/string properties). Evaluated eagerly is acceptable.")]
