using MotoRent.Web.Models.Enums;
using MotoRent.Web.Services.Common;
using MotoRent.Web.ViewModels.Vehicles;

namespace MotoRent.Web.Services.Interfaces;

public interface IVehicleService
{
    // --- Customer Catalog & Details (UC02) ---
    Task<HomeIndexVm> GetHomeIndexDataAsync();
    Task<VehicleCatalogResultVm> GetCatalogAsync(VehicleFilterVm filter);
    Task<VehicleDetailVm?> GetVehicleDetailAsync(int id, DateTime? pickupAt, DateTime? returnAt, bool canViewFullPlate = false);

    // --- Admin VehicleType Management (UC04 - A02) ---
    Task<IReadOnlyList<VehicleTypeListItemVm>> GetVehicleTypesAsync(bool onlyActive = false);
    Task<VehicleTypeFormVm?> GetVehicleTypeForEditAsync(int id);
    Task<ServiceResult<int>> CreateVehicleTypeAsync(VehicleTypeFormVm model);
    Task<ServiceResult> UpdateVehicleTypeAsync(VehicleTypeFormVm model);
    Task<ServiceResult> DeleteVehicleTypeAsync(int id);

    // --- Admin Vehicle Fleet Management (UC04 - A03) ---
    Task<AdminVehicleListResultVm> GetAdminVehiclesAsync(AdminVehicleFilterVm filter);
    Task<VehicleFormVm?> GetVehicleForEditAsync(int id);
    Task<ServiceResult<int>> CreateVehicleAsync(VehicleFormVm model);
    Task<ServiceResult> UpdateVehicleAsync(VehicleFormVm model);
    Task<ServiceResult> ChangeVehicleStatusAsync(int id, VehicleStatus newStatus);
    Task<ServiceResult> DeleteVehicleAsync(int id);
}
