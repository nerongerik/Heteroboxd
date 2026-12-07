using Heteroboxd.Shared.Models.DTO;
using Heteroboxd.Shared.Repository;

namespace Heteroboxd.API.Service
{
    public interface IWrappingService
    {
        Task<WrappingDto?> Get(string userName, int year, CancellationToken cancellationToken);
    }

    public class WrappingService(IWrappingRepository repository) : IWrappingService
    {
        public Task<WrappingDto?> Get(string userName, int year, CancellationToken cancellationToken) =>
            repository.Get(userName, year, cancellationToken);
    }
}
