using Microsoft.EntityFrameworkCore;

class Program
{
    static void Main()
    {
        using var db = new AppDb();
        db.Database.OpenConnection();
        db.Database.EnsureCreated();


        // Seed
        var alice = new Customer { Name = "Alice" };
        var bob = new Customer { Name = "Bob" };

        db.Customers.AddRange(alice, bob);
        db.Orders.AddRange(
            new Order { Number = "A-100", Customer = alice },
            new Order { Number = "A-101", Customer = alice },
            new Order { Number = "ORPHAN", CustomerId = null }
        );

        db.SaveChanges();

        Console.WriteLine("\n==== Query#1: LEFT JOIN: Customer & Orders (keep all customers) ====");
        var leftQuery = db.Customers.LeftJoin(db.Orders, cust => cust.Id, ord => ord.CustomerId, (cust, ord) =>
            new
            {
                Customer = cust.Name,
                Order = ord != null ? ord.Number : "No Order"
            });
        foreach (var row in leftQuery)
            Console.WriteLine($"{row.Customer,-5} | {row.Order}");

        Console.WriteLine("\n==== Query#2: RIGHT JOIN: Customer <- Orders (keep all Orders) ====");

        var rightQuery = db.Customers.RightJoin(db.Orders, cust => cust.Id, ord => ord.CustomerId, (cust, ord) =>
            new
            {
                Order = ord != null ? ord.Number : "(no order)",
                Customer = cust != null ? cust.Name : "(no customer)"
            });

        foreach (var row in rightQuery)
            Console.WriteLine($"{row.Order, -8} | {row.Customer}");
    }
}
