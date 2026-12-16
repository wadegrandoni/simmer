using Simmer.Core.Data.Entities;

namespace Simmer.Core.Data.Repositories;

public interface ISessionRepository
{
    Task<TrainingSession> CreateSessionAsync(TrainingSession session);
    Task<TrainingSession?> GetSessionByIdAsync(int id);
    Task<IEnumerable<TrainingSession>> GetAllSessionsAsync();
    Task UpdateSessionAsync(TrainingSession session);
    Task DeleteSessionAsync(int id);

    Task AddSimulationEventAsync(SimulationEvent simulationEvent);
    Task<IEnumerable<SimulationEvent>> GetEventsForSessionAsync(int sessionId);

    Task AddEvaluationResultAsync(EvaluationResult result);
    Task<IEnumerable<EvaluationResult>> GetEvaluationsForSessionAsync(int sessionId);

    Task<Setting?> GetSettingAsync(string key);
    Task SetSettingAsync(string key, string value);
}
