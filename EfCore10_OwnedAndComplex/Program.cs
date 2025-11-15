using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

// ---------------------------
// Domain types
// ---------------------------

// Complex type
public class Money
{
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
}

// Owned entity types
public class Address 
{
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "US";
}

// Owned entity 
public class Contact
{
    public string Type { get; set; } = "";  
    public string Value { get; set; } = "";
}


public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    // Owned (single)
    public Address Address { get; set; } = new();

    // Owned collection
    public ICollection<Contact> Contacts { get; set; } = new List<Contact>();
}

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    // Complex type (reused also on OrderLine)
    public Money Price { get; set; } = new();
}

public class Order
{
    public int Id { get; set; }
    public DateTime PlacedAt { get; set; } = DateTime.UtcNow;

    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public ICollection<OrderLine> Lines { get; set; } = new List<OrderLine>();

    public Address ShippingAddress { get; set; } = new();
}

public class OrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    public int Quantity { get; set; }

    public Money UnitPrice { get; set; } = new();
}

public class AppDb : DbContext
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var cs = "Server=localhost,1433;User ID=sa;Password=Pastor1987;TrustServerCertificate=True;Database=Ef10OwnedComplexDemo";
        options.UseSqlServer(cs)
               .EnableSensitiveDataLogging()
               .LogTo(Console.WriteLine, LogLevel.Information);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        
        modelBuilder.Entity<Customer>(eb =>
        {
            eb.ToTable("Customers");
            eb.HasKey(c => c.Id);

            eb.OwnsOne(c => c.Address, nb =>
            {
                nb.Property(a => a.Street).HasMaxLength(200);
                nb.Property(a => a.City).HasMaxLength(100);
                nb.Property(a => a.Country).HasMaxLength(50);
                nb.ToTable("Customers"); 
            });

            
            eb.OwnsMany(c => c.Contacts, nb =>
            {
                nb.ToTable("CustomerContacts");
                nb.WithOwner().HasForeignKey("CustomerId");
                nb.Property<int>("Id"); 
                nb.HasKey("Id");
                nb.Property(p => p.Type).HasMaxLength(32);
                nb.Property(p => p.Value).HasMaxLength(256);
            });
        });

        
        modelBuilder.Entity<Order>(eb =>
        {
            eb.ToTable("Orders");
            eb.HasKey(o => o.Id);

            eb.HasOne(o => o.Customer)
              .WithMany()
              .HasForeignKey(o => o.CustomerId);

            eb.OwnsOne(o => o.ShippingAddress, nb =>
            {
                nb.ToTable("Orders");
                nb.Property(a => a.Street).HasMaxLength(200);
                nb.Property(a => a.City).HasMaxLength(100);
                nb.Property(a => a.Country).HasMaxLength(50);
            });
        });

        modelBuilder.Entity<OrderLine>(eb =>
        {
            eb.ToTable("OrderLines");
            eb.HasKey(ol => ol.Id);
            eb.HasOne(ol => ol.Order).WithMany(o => o.Lines).HasForeignKey(ol => ol.OrderId);
            eb.HasOne(ol => ol.Product).WithMany().HasForeignKey(ol => ol.ProductId);
        });

        // ---------- Complex types ----------
        // Reusable money complex type on Product and OrderLine.

        modelBuilder.Entity<Product>(eb =>
        {
            eb.ToTable("Products");
            eb.HasKey(p => p.Id);

            eb.ComplexProperty(p => p.Price, nb =>
            {
                nb.Property(m => m.Amount).HasColumnType("decimal(18,2)");
                nb.Property(m => m.Currency).HasMaxLength(3);
            });
        });

        modelBuilder.Entity<OrderLine>(eb =>
        {
            eb.ComplexProperty(ol => ol.UnitPrice, nb =>
            {
                nb.Property(m => m.Amount).HasColumnType("decimal(18,2)");
                nb.Property(m => m.Currency).HasMaxLength(3);
            });
        });
    }
}


public class Program
{
    public static void Main()
    {
        using var db = new AppDb();
        db.Database.EnsureDeleted();
        db.Database.EnsureCreated();

        // Seed: customers with owned Address + Contacts
        var cust = new Customer
        {
            Name = "Alice",
            Address = new Address { Street = "123 Main St", City = "Denver", Country = "US" },
            Contacts =
            {
                new Contact { Type = "email", Value = "alice@example.com" },
                new Contact { Type = "phone", Value = "+1-555-1234" }
            }
        };
        db.Customers.Add(cust);

        // Products with complex type Price
        var tshirt = new Product { Name = "T-Shirt", Price = new Money { Amount = 25.00m, Currency = "USD" } };
        var mug    = new Product { Name = "Mug",     Price = new Money { Amount = 10.00m, Currency = "USD" } };
        db.Products.AddRange(tshirt, mug);
        db.SaveChanges();

        // Order with owned ShippingAddress, OrderLines using complex UnitPrice
        var order = new Order
        {
            CustomerId = cust.Id,
            PlacedAt = DateTime.UtcNow,
            ShippingAddress = new Address { Street = "123 Main St", City = "Denver", Country = "US" },
            Lines =
            {
                new OrderLine { ProductId = tshirt.Id, Quantity = 2, UnitPrice = new Money { Amount = 22.50m, Currency = "USD" } },
                new OrderLine { ProductId = mug.Id,    Quantity = 1, UnitPrice = new Money { Amount =  9.50m, Currency = "USD" } },
            }
        };
        db.Orders.Add(order);
        db.SaveChanges();

        Console.WriteLine("\n=== Query (Owned): Customers with their Contacts (OwnsMany) ===");
        var customersWithContacts = db.Customers
            .Include(c => c.Contacts)
            .AsNoTracking()
            .ToList();

        foreach (var c in customersWithContacts)
        {
            Console.WriteLine($"{c.Name} @ {c.Address.City}, {c.Address.Country}");
            foreach (var ct in c.Contacts)
                Console.WriteLine($" - {ct.Type}: {ct.Value}");
        }

        Console.WriteLine("\n=== Query (Complex): Products priced > $15 (Money.Amount) ===");
        var pricey = db.Products
            .Where(p => p.Price.Amount > 15)
            .Select(p => new { p.Name, p.Price.Amount, p.Price.Currency })
            .AsNoTracking()
            .ToList();

        foreach (var p in pricey)
            Console.WriteLine($"{p.Name} -> {p.Amount} {p.Currency}");

        Console.WriteLine("\n=== Update-in-place (Complex): Discount 10% on all OrderLine.UnitPrice ===");
        db.OrderLines.ExecuteUpdate(s =>
            s.SetProperty(ol => ol.UnitPrice.Amount, ol => ol.UnitPrice.Amount * 0.9m));

        var lines = db.OrderLines.Include(l => l.Product).AsNoTracking().ToList();
        foreach (var l in lines)
            Console.WriteLine($"{l.Product.Name} x{l.Quantity} -> {l.UnitPrice.Amount} {l.UnitPrice.Currency}");

        Console.WriteLine("\nDone.");
    }
}