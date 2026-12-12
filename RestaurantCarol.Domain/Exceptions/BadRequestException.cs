using System;

namespace RestaurantCarol.Domain.Exceptions;

public abstract class BadRequestException : Exception
{
    protected BadRequestException(string message) : base(message)
    {
    }
}

public class ValidationBadRequestException : BadRequestException
{
    public ValidationBadRequestException(string message) : base(message)
    {
    }
}
