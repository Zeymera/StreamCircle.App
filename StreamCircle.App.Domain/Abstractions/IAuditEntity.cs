namespace StreamCircle.App.Domain.Abstractions;

public interface IAuditEntity
{
    DateTime CreatedAt { get; set; }
    int CreatedBy { get; set; }
    DateTime? UpdatedAt { get; set; }
    int? UpdatedBy { get; set; }
}
