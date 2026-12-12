using System;

namespace RestaurantCarol.Domain.Exceptions;

/// <summary>
/// The database refused a record because an equal one already exists (a unique index), e.g. the same
/// online payment confirmed twice at the same moment. The caller decides what that means.
/// It is deliberately NOT a <see cref="BadRequestException"/>: a duplicate payment is not the customer's
/// mistake and must not be refunded (the order already exists); left uncaught it is a server error (500).
/// </summary>
public class DuplicateEntryException : Exception
{
    public DuplicateEntryException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
