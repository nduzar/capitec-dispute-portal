namespace DisputePortal.Domain.Transactions;

public enum TransactionDirection
{
    Debit = 1,
    Credit = 2,
}

public enum TransactionStatus
{
    Pending = 1,
    Posted = 2,
}

public enum TransactionChannel
{
    Card = 1,
    Online = 2,
    DebitOrder = 3,
    Eft = 4,
    Atm = 5,
    Internal = 6,
}

public enum TransactionCategory
{
    Groceries = 1,
    Fuel = 2,
    Dining = 3,
    Shopping = 4,
    Subscriptions = 5,
    Utilities = 6,
    Insurance = 7,
    Transport = 8,
    Transfers = 9,
    Income = 10,
    Cash = 11,
    Entertainment = 12,
    Health = 13,
    Refunds = 14,
}
