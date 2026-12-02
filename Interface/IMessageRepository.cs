using System.Collections.Generic;
using System.Threading.Tasks;
using SankalpAPI.Model;

namespace SankalpAPI.Interface
{
    public interface IMessageRepository
    {
        Task<List<PersonalizedMessageDto>> GetUnsyncedMessagesAndMarkSyncedAsync(string DeviceID, long? portalId = null, long? msg_id = null);
        Task<long> CreateNotificationAsync(string DeviceID, string? msg_id);
        Task<int> MarkMessagesAsSyncedAsync(List<long> notificationIds, string? deviceId = null);
        Task<List<PersonalizedMessageDto>> GetMessageHistoryAsync(string DeviceID, List<string>? interestIds = null, long? portalId = null);
        Task<(bool hasExistingLog, int unsyncedCount)> CheckBroadcastSyncStatusAsync(string deviceId, List<string>? interestIds = null, long? portalId = null);
        Task<PersonalizedMessageDto?> GetMessageByIdAsync(long msgId);
        Task<List<BroadcastMessageDto>> GetBroadcastMessagesAsync(string deviceId);
        Task<List<BroadcastMessageDto>> GetBroadcastMessagesAsync(GetBroadCastMessageRequest request);
        Task<int> UpdateBroadcastActiveStatusAsync(long bmsgId, string isActive, string? updatedBy);
        Task<int> UpdateBroadcastValidityAsync(long bmsgId, short validityInMinutes, string? updatedBy);
        Task<List<MessageTypeDto>> GetMessageTypesAsync();
        Task<string?> GetMessageTypeAbbreviationAsync(long mesgTypeId);
        Task<long> InsertBroadcastMessageAsync(InsertBroadcastMessageRequest request);
        Task<int> UpdateBroadcastAttachmentPathsAsync(
            long bmsgId,
            string? photo1Path,
            string? photo2Path,
            string? videoPath,
            string? documentPath,
            string? audioPath);
        Task<int> DeleteBroadcastMessageAsync(long bmsgId);
        Task<BroadcastMessageDto?> GetBroadcastMessageByIdAsync(long bmsgId);
        Task<long> InsertInterestWiseMessageAsync(InsertInterestWiseMessageRequest request);
        Task<List<InterestWiseMessageDto>> GetInterestWiseMessagesAsync(long? interestId = null);
        Task<bool> BroadcastMessageExistsAsync(long bmsgId);
        Task<int> UpdateBroadcastVerifiedStatusAsync(long bmsgId, bool isVerified, string? verifiedBy, string? verifiedIp);
        Task<int> UpdateBroadcastApprovedStatusAsync(long bmsgId, bool isApproved, string? approvedBy, string? approvedIp);
        Task<int> UpdateBroadcastDeletedStatusAsync(long bmsgId, bool isDeleted, string? deletedBy, string? deletedIp);
        Task<int> ForwardDraftMessagesAsync(IReadOnlyCollection<long> bmsgIds, string userRole, string actionBy, string? actionIp);
    }
}
