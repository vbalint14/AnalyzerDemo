using ParcelDesk;

return Commands.Run(args);

internal static class Commands
{
    public static int Run(string[] args)
    {
        try
        {
            var command = args.FirstOrDefault() ?? "demo";
            switch (command)
            {
                case "demo":
                    RunDemo(Option(args, "--output") ?? ".demo-output/orders.json");
                    return 0;
                case "show":
                    var path = Option(args, "--input") ?? ".demo-output/orders.json";
                    var store = new JsonStore();
                    store.PrintSummary(store.Load(path));
                    return 0;
                case "check":
                    SelfCheck();
                    return 0;
                case "help":
                    Console.WriteLine("demo [--output path] | show [--input path] | check");
                    return 0;
                default:
                    Console.Error.WriteLine("Unknown command. Use help.");
                    return 2;
            }
        }
        catch (Exception error) when (error is ArgumentException
            or InvalidOperationException or IOException or KeyNotFoundException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    private static void RunDemo(string output)
    {
        var inventory = CreateInventory();
        var service = new OrderService(inventory, new Pricing());
        var first = service.Place(new("Mira", "central", true),
            [("BAG", 2), ("BOTTLE", 1)], "MEMBER");
        service.Pay(first.Id);
        service.Ship(first.Id, "DEMO-1001");

        service.Place(new("Noah", "north", false), [("NOTE", 1)]);
        var third = service.Place(new("Lena", "south", false),
            [("BOTTLE", 3)], "WELCOME", express: true);
        service.Pay(third.Id);
        var fourth = service.Place(new("Omar", "central", false), [("BAG", 1)]);
        service.Cancel(fourth.Id, "Customer changed the delivery plan.");

        var fifth = service.Place(new("Iris", "north", true), [("NOTE", 5)]);
        service.Pay(fifth.Id);
        service.Ship(fifth.Id, "DEMO-1005");
        service.Place(new("Eli", "central", false), [("NOTE", 1), ("PEN", 2)]);

        var problems = service.ValidateState();
        if (problems.Count > 0)
            throw new InvalidOperationException(string.Join("; ", problems));
        new JsonStore().Save(output, service.List(), inventory.Snapshot());
        Console.WriteLine($"Saved {service.List().Count} orders to {Path.GetFullPath(output)}");
        Console.WriteLine($"Paid revenue: {Money.Display(service.PaidRevenue())}");
        foreach (var stock in inventory.Snapshot().Where(stock => stock.Available <= stock.ReorderPoint))
            Console.WriteLine($"Restock recommended: {stock.Sku}");
    }

    private static Inventory CreateInventory()
    {
        var inventory = new Inventory();
        inventory.AddProduct(new("BAG", "Canvas bag", 24m, 0.20m, 5), 20);
        inventory.AddProduct(new("BOTTLE", "Steel bottle", 18m, 0.20m, 8), 30);
        inventory.AddProduct(new("NOTE", "Notebook", 6m, 0.20m, 10), 50);
        inventory.AddProduct(new("PEN", "Blue pen", 2m, 0.20m, 20), 100);
        return inventory;
    }

    private static void SelfCheck()
    {
        var inventory = CreateInventory();
        var service = new OrderService(inventory, new Pricing());
        var order = service.Place(new("Test", "central", false),
            [("NOTE", 2), ("NOTE", 3)]);
        if (inventory.Snapshot().Single(stock => stock.Sku == "NOTE").Reserved != 5)
            throw new InvalidOperationException("Duplicate SKU reservation failed.");
        service.Cancel(order.Id, "Test cancellation");
        if (inventory.Snapshot().Single(stock => stock.Sku == "NOTE").Reserved != 0)
            throw new InvalidOperationException("Cancellation did not release stock.");
        var before = inventory.Snapshot();
        try
        {
            service.Place(new("Test", "central", false), [("NOTE", 10000)]);
            throw new InvalidOperationException("Missing stock validation.");
        }
        catch (InvalidOperationException error) when (error.Message.Contains("Not enough stock"))
        {
            if (!inventory.Snapshot().SequenceEqual(before))
                throw new InvalidOperationException("A failed order changed stock.");
        }
        var paid = service.Place(new("Test", "central", true), [("BAG", 1)]);
        service.Pay(paid.Id);
        service.Ship(paid.Id, "CHECK-1");
        if (service.ValidateState().Count != 0 || service.PaidRevenue() <= 0)
            throw new InvalidOperationException("Paid order validation failed.");
        Console.WriteLine("PASS: reservations, cancellation, failed orders and shipping.");
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        if (index < 0)
            return null;
        if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
            throw new ArgumentException($"Missing value for {name}.");
        return args[index + 1];
    }
}
