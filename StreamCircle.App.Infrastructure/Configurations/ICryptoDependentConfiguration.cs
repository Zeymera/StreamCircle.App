namespace StreamCircle.App.Infrastructure.Configurations;

// Marks IEntityTypeConfiguration<T> implementations that need IEmailCryptoService injected via
// constructor, so AppDbContext can exclude them from ApplyConfigurationsFromAssembly's
// parameterless Activator.CreateInstance and apply them manually instead.
internal interface ICryptoDependentConfiguration;
