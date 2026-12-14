using System.Collections.Concurrent;
using BuildingControl.Web.Models;

namespace BuildingControl.Web.Services
{
    // Останні стани виконавчих механізмів
    public sealed class ActuatorStateCache
    {
        private readonly ConcurrentDictionary<string, ActuatorState> _states = new();

        public void Update(ActuatorState state) => _states[state.Topic] = state;

        public List<ActuatorState> GetAll() => _states.Values.OrderBy(s => s.Topic).ToList();

        public ActuatorState? Get(string topic) => _states.TryGetValue(topic, out ActuatorState? s) ? s : null;
    }
}
