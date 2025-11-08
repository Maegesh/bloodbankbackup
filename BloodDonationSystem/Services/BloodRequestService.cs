using BloodBankSystem.Models;
using BloodDonationSystem.Dtos;
using BloodDonationSystem.Interfaces;
using BloodBankSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace BloodDonationSystem.Services
{
    public class BloodRequestService
    {
        private readonly IBloodRequest _bloodRequestRepo;
        private readonly BloodContext _context;

        public BloodRequestService(IBloodRequest bloodRequestRepo, BloodContext context)
        {
            _bloodRequestRepo = bloodRequestRepo;
            _context = context;
        }

        public async Task<IEnumerable<BloodRequestResponseDto>> GetAllBloodRequests()
        {
            var requests = await _bloodRequestRepo.GetAllBloodRequests();
            return requests.Select(MapToResponseDto);
        }

        public async Task<BloodRequestResponseDto> GetBloodRequestById(int id)
        {
            var request = await _bloodRequestRepo.GetBloodRequestById(id);
            if (request == null)
                throw new KeyNotFoundException($"Blood Request with Id {id} not found");

            return MapToResponseDto(request);
        }

        public async Task<IEnumerable<BloodRequestResponseDto>> GetBloodRequestsByRecipient(int recipientId)
        {
            var requests = await _bloodRequestRepo.GetBloodRequestsByRecipient(recipientId);
            return requests.Select(MapToResponseDto);
        }

        public async Task<IEnumerable<BloodRequestResponseDto>> GetBloodRequestsByBloodGroup(string bloodGroup)
        {
            var requests = await _bloodRequestRepo.GetBloodRequestsByBloodGroup(bloodGroup);
            return requests.Select(MapToResponseDto);
        }

        public async Task<IEnumerable<BloodRequestResponseDto>> GetPendingBloodRequests()
        {
            var requests = await _bloodRequestRepo.GetPendingBloodRequests();
            return requests.Select(MapToResponseDto);
        }

        public async Task<BloodRequestResponseDto> CreateBloodRequest(BloodRequestCreateDto requestDto)
        {
            var bloodRequest = new BloodRequest
            {
                RecipientId = requestDto.RecipientId,
                BloodGroupNeeded = requestDto.BloodGroupNeeded,
                Quantity = requestDto.Quantity
            };

            var created = await _bloodRequestRepo.CreateBloodRequest(bloodRequest);
            
            // Auto-notify matching donors and admin
            await NotifyMatchingDonors(created);
            
            return MapToResponseDto(created);
        }

        private async Task NotifyMatchingDonors(BloodRequest request)
        {
            // Find matching eligible donors
            var matchingDonors = await _context.DonorProfiles
                .Include(d => d.User)
                .Where(d => d.BloodGroup == request.BloodGroupNeeded && d.EligibilityStatus == true)
                .ToListAsync();

            // Create links and notify each donor
            foreach (var donor in matchingDonors)
            {
                // Create donor-request link
                var link = new DonorRequestLink
                {
                    DonorId = donor.Id,
                    RequestId = request.Id
                };
                _context.DonorRequestLinks.Add(link);

                // Notify donor
                var notification = new NotificationLog
                {
                    UserId = donor.UserId,
                    Message = $"New blood request: {request.BloodGroupNeeded} ({request.Quantity} units needed). Please accept or decline."
                };
                _context.NotificationLogs.Add(notification);
            }

            // Notify admin
            var admins = await _context.Users.Where(u => u.Role == UserRole.Admin).ToListAsync();
            foreach (var admin in admins)
            {
                var adminNotification = new NotificationLog
                {
                    UserId = admin.Id,
                    Message = $"New blood request: {request.BloodGroupNeeded} ({request.Quantity} units). {matchingDonors.Count} donors notified."
                };
                _context.NotificationLogs.Add(adminNotification);
            }

            await _context.SaveChangesAsync();
        }

        public async Task<BloodRequestResponseDto> UpdateBloodRequest(int id, BloodRequestUpdateDto requestDto)
        {
            var bloodRequest = new BloodRequest
            {
                Status = requestDto.Status
            };

            var updated = await _bloodRequestRepo.UpdateBloodRequest(id, bloodRequest);
            return MapToResponseDto(updated);
        }

        public async Task<BloodRequestResponseDto> DeleteBloodRequest(int id)
        {
            var deleted = await _bloodRequestRepo.DeleteBloodRequest(id);
            return MapToResponseDto(deleted);
        }

        private BloodRequestResponseDto MapToResponseDto(BloodRequest request)
        {
            return new BloodRequestResponseDto
            {
                Id = request.Id,
                RecipientId = request.RecipientId,
                RecipientName = $"{request.Recipient?.User?.FirstName} {request.Recipient?.User?.LastName}".Trim(),
                HospitalName = request.Recipient?.HospitalName ?? "Unknown Hospital",
                BloodGroupNeeded = request.BloodGroupNeeded,
                Quantity = request.Quantity,
                RequestDate = request.RequestDate,
                Status = request.Status,
                LinkedDonorsCount = request.DonorRequestLinks?.Count ?? 0
            };
        }
    }
}