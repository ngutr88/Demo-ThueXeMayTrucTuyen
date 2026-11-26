using MotoRent.Web.Models.Entities;
using MotoRent.Web.Services.Common;
using MotoRent.Web.ViewModels.Account;

namespace MotoRent.Web.Services.Interfaces;

public interface IAuthService
{
    Task<ServiceResult<User>> RegisterCustomerAsync(RegisterVm model);
    Task<ServiceResult<User>> ValidateLoginAsync(string email, string password);
    Task<User?> GetUserByIdAsync(int userId);
    Task<ServiceResult> UpdateProfileAsync(int userId, ProfileVm model);
    Task<ServiceResult> ChangePasswordAsync(int userId, ChangePasswordVm model);
}
