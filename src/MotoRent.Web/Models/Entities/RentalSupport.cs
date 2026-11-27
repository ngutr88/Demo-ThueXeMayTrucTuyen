using Microsoft.EntityFrameworkCore;

namespace MotoRent.Web.Models.Entities;

[Index(nameof(RentalOrderId), nameof(DueAt), IsUnique = true)]
public class RentalReminder
{
    public int Id { get; set; }
    public int RentalOrderId { get; set; }
    public RentalOrder RentalOrder { get; set; } = null!;
    public DateTime DueAt { get; set; }
    public bool Acknowledged { get; set; }
}

public enum ExtensionState { Pending, Approved, Declined }

public class RentalExtensionRequest
{
    public int Id { get; set; }
    public int RentalOrderId { get; set; }
    public RentalOrder RentalOrder { get; set; } = null!;
    public DateTime OriginalDue { get; set; }
    public DateTime ProposedDue { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int? ReviewerId { get; set; }
    public ExtensionState State { get; set; }
}

[Index(nameof(RentalOrderId), IsUnique = true)]
public class SharedRentalLocation
{
    public int Id { get; set; }
    public int RentalOrderId { get; set; }
    public RentalOrder RentalOrder { get; set; } = null!;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double Accuracy { get; set; }
    public DateTime SharedAt { get; set; }
}
