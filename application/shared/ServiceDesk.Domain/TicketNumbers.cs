namespace ServiceDesk.Domain;

public static class TicketNumbers
{
    public static string Format(int number) => $"SD-{number}";
}
