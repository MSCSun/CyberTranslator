using CyberTranslator.Core.Models;

namespace CyberTranslator.Infrastructure.Abstractions;

public interface ICommonPhraseStore
{
    Task<PagedResult<CommonPhrase>> SearchAsync(Guid userId, CommonPhraseQuery query);
    Task<CommonPhrase> CreateAsync(Guid userId, CommonPhraseRequest request);
    Task<CommonPhrase?> UpdateAsync(Guid userId, Guid id, CommonPhraseRequest request);
    Task<bool> DeleteAsync(Guid userId, Guid id);
}
