using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ProductDetails Details { get; set; } = new();
}

// Stored as JSON in a single column
public class ProductDetails
{
    public string? Color { get; set; }
    public Dimensions? Size { get; set; }
    public List<string> Tags { get; set; } = new();
}
public class Dimensions { public decimal W { get; set; } public decimal H { get; set; } }

public class AppDb : DbContext
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var cs = "Server=localhost,1433;User ID=sa;Password=Pastor1987;TrustServerCertificate=True;Database=Ef10JsonDemo";
        options.UseSqlServer(cs)
               .EnableSensitiveDataLogging()
               .LogTo(Console.WriteLine, LogLevel.Information);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(eb =>
        {
            eb.ToTable("Products");
            eb.HasKey(p => p.Id);

            // Map the owned type to a single JSON column in SQL Server
            eb.OwnsOne(p => p.Details, nb =>
            {
                nb.ToJson();                  // <-- EF maps to nvarchar(max) JSON and translates JSON_VALUE/OPENJSON
                nb.Property(d => d.Color);
                nb.OwnsOne(d => d.Size);
                nb.Property(d => d.Tags);
            });

            // OPTIONAL: computed column for a JSON path + an index (helps filtering by Color)
            eb.Property<string>("Details_Color")
              .HasComputedColumnSql("JSON_VALUE([Details],'$.Color')", stored: true);
            eb.HasIndex("Details_Color");
        });
    }
}

class Program
{
    static void Main()
    {
        using var db = new AppDb();
        db.Database.EnsureDeleted();
        db.Database.EnsureCreated();
        
        db.Products.AddRange(
            new Product { Name = "T-Shirt", Details = new() { Color = "Red",  Size = new(){W=50,H=70}, Tags = ["clothes","sale"] } },
            new Product { Name = "Mug",     Details = new() { Color = "Blue", Size = new(){W=8,H=9},   Tags = ["kitchen"] } },
            new Product { Name = "Cap",     Details = new() { Color = "Red",  Tags = ["clothes"] } }
        );
        db.SaveChanges();

        Console.WriteLine("\n === Query #1: Filter By Details.Color = Red === ");
        var filteredItems = db.Products
            .Where(p => p.Details.Color == "Red")
            .ToList();

        foreach (var product in filteredItems)
            Console.WriteLine($"{product.Name} | Color={product.Details.Color}");


        Console.WriteLine("\n === Query #2: JSON nested, take Size.W >= X === ");

        var itemsFilteredPerSize = db.Products
            .Where(pro => pro.Details.Size.W >= 30)
            .ToList();

        foreach (var product in itemsFilteredPerSize)
            Console.WriteLine($"{product.Name} | Size(W)={product.Details.Size?.W.ToString() ?? "It's null"}");

        Console.WriteLine("\n === Query #3: Perform an update === ");
        var rowToUpdate = db.Products
        .Where(pro => pro.Details.Color == "Red" && pro.Details.Size == null)
        .ToList();

        rowToUpdate.ForEach(pro => pro.Details.Color = "Black");
        db.SaveChanges();

        foreach (var p in db.Products.AsNoTracking())
            Console.WriteLine($"{p.Name} | Color={p.Details.Color}");
    }
}
