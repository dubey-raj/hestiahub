namespace SmartSociety.Domain.Societies;

public sealed class Building
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public required string Name { get; set; }
}

public sealed class Wing
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid BuildingId { get; set; }
    public required string Name { get; set; }
}

public sealed class Floor
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid WingId { get; set; }
    public required string Name { get; set; }
}

public enum FlatOccupancyStatus
{
    Vacant = 1,
    OwnerOccupied = 2,
    TenantOccupied = 3
}

public sealed class Flat
{
    public Guid Id { get; set; }
    public Guid SocietyId { get; set; }
    public Guid FloorId { get; set; }
    public required string Identifier { get; set; }
    public required string Type { get; set; }
    public decimal Area { get; set; }
    public int ParkingCount { get; set; }
    public bool UsesSharedParking { get; set; }
    public FlatOccupancyStatus OccupancyStatus { get; set; }
}
