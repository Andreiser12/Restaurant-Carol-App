using Microsoft.Extensions.Logging;
using RestaurantCarol.Application.Mapping;
using RestaurantCarol.Domain.Entities;
using RestaurantCarol.Domain.Enums;
using RestaurantCarol.Domain.Interfaces;
using RestaurantCarol.Application.Logging;
using RestaurantCarol.Shared.DTOs.Auth;

namespace RestaurantCarol.Application.Contexts;

/// <summary>Application layer: login and registration rules (password check, token, activity log).</summary>
public class AuthContext : IAuthContext
{
    private readonly IUserRepository _userRepository;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger _activityLog;

    public AuthContext(IUserRepository userRepository, ITokenService tokenService, IPasswordHasher passwordHasher,
        ILoggerFactory loggerFactory)
    {
        _userRepository = userRepository;
        _tokenService = tokenService;
        _passwordHasher = passwordHasher;
        _activityLog = loggerFactory.CreateLogger(ActivityLog.Category);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Fail("Email and password are required.");
        }

        var user = await _userRepository.GetByEmailAsync(NormalizeEmail(request.Email));

        // The same message for "unknown email" and "wrong password": otherwise an attacker
        // could find out which email addresses have an account on the site.
        if (user == null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            _activityLog.LogWarning("Failed login for {Email}", NormalizeEmail(request.Email));
            return Fail("Invalid email or password.");
        }

        _activityLog.LogInformation("Successful login: {Email} ({Role})", user.Email, user.Role);

        return new AuthResponse
        {
            Success = true,
            Message = "Authentication successful.",
            Token = _tokenService.GenerateToken(user),
            User = DtoMapper.ToDto(user)
        };
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var email = NormalizeEmail(request.Email);
        if (await _userRepository.EmailExistsAsync(email))
        {
            return Fail("An account with this email address already exists.");
        }

        var newUser = new User
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = email,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            PasswordHash = _passwordHasher.Hash(request.Password),
            // The role is fixed on the server. Staff accounts (chef, delivery driver, manager)
            // cannot be created through public registration.
            Role = UserRole.Customer,
            LoyaltyPoints = 0
        };

        newUser.Id = await _userRepository.CreateUserAsync(newUser);
        _activityLog.LogInformation("New customer account created: {Email} (id {UserId})", newUser.Email, newUser.Id);

        return new AuthResponse
        {
            Success = true,
            Message = "Account registered successfully.",
            Token = _tokenService.GenerateToken(newUser),
            User = DtoMapper.ToDto(newUser)
        };
    }

    public async Task<UserDto?> GetUserByIdAsync(int userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        return user == null ? null : DtoMapper.ToDto(user);
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static AuthResponse Fail(string message) => new() { Success = false, Message = message };
}
