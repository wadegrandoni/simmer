using Microsoft.EntityFrameworkCore;
using Simmer.Core.Data.Entities;

namespace Simmer.Core.Data.Repositories;

public class SessionRepository : ISessionRepository
{
    private readonly SimmerDbContext _context;

    public SessionRepository(SimmerDbContext context)
    {
        _context = context;
    }

    public async Task<TrainingSession> CreateSessionAsync(TrainingSession session)
    {
        _context.TrainingSessions.Add(session);
        await _context.SaveChangesAsync();
        return session;
    }

    public async Task<TrainingSession?> GetSessionByIdAsync(int id)
    {
        return await _context.TrainingSessions
            .Include(s => s.SimulationEvents)
            .Include(s => s.EvaluationResults)
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<IEnumerable<TrainingSession>> GetAllSessionsAsync()
    {
        return await _context.TrainingSessions
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();
    }

    public async Task UpdateSessionAsync(TrainingSession session)
    {
        _context.TrainingSessions.Update(session);
        await _context.SaveChangesAsync();
    }

    public async Task DeleteSessionAsync(int id)
    {
        var session = await _context.TrainingSessions.FindAsync(id);
        if (session != null)
        {
            _context.TrainingSessions.Remove(session);
            await _context.SaveChangesAsync();
        }
    }

    public async Task AddSimulationEventAsync(SimulationEvent simulationEvent)
    {
        _context.SimulationEvents.Add(simulationEvent);
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<SimulationEvent>> GetEventsForSessionAsync(int sessionId)
    {
        return await _context.SimulationEvents
            .Where(e => e.SessionId == sessionId)
            .OrderBy(e => e.Timestamp)
            .ToListAsync();
    }

    public async Task AddEvaluationResultAsync(EvaluationResult result)
    {
        _context.EvaluationResults.Add(result);
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<EvaluationResult>> GetEvaluationsForSessionAsync(int sessionId)
    {
        return await _context.EvaluationResults
            .Where(e => e.SessionId == sessionId)
            .OrderByDescending(e => e.EvaluatedAt)
            .ToListAsync();
    }

    public async Task<Setting?> GetSettingAsync(string key)
    {
        return await _context.Settings.FindAsync(key);
    }

    public async Task SetSettingAsync(string key, string value)
    {
        var setting = await _context.Settings.FindAsync(key);
        if (setting == null)
        {
            setting = new Setting
            {
                Key = key,
                Value = value,
                UpdatedAt = DateTime.UtcNow
            };
            _context.Settings.Add(setting);
        }
        else
        {
            setting.Value = value;
            setting.UpdatedAt = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
    }
}
