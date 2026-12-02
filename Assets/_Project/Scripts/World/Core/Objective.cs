using System;
using UnityEngine;
using UnityEngine.Events;

namespace CyberShooter.World
{
    /// <summary>
    /// Estado de un objetivo individual.
    /// </summary>
    public enum ObjectiveState
    {
        Inactive = 0,     // No iniciado
        Active = 1,       // En progreso
        Completed = 2,    // Completado con exito
        Failed = 3        // Fallado (no recuperable sin reinicio)
    }

    /// <summary>
    /// Tipo de objetivo para categorizacion y HUD.
    /// </summary>
    public enum ObjectiveType
    {
        None = 0,
        Eliminate = 1,        // Eliminar X enemigos
        Defend = 2,           // Defender area/objetivo por tiempo
        Reach = 3,            // Llegar a posicion
        Investigate = 4,      // Interactuar con objeto/area
        Activate = 5,         // Activar dispositivo
        Deactivate = 6,       // Desactivar dispositivo
        Retrieve = 7,         // Recoger objeto y llevarlo
        Survive = 8,          // Sobrevivir X tiempo
        Scan = 9,             // Escanear objetivo
        Hack = 10,            // Hackear terminal
        Destroy = 11,         // Destruir objetivo especifico
        Escort = 12           // Escoltar NPC/vehiculo
    }

    /// <summary>
    /// Definicion de datos de un objetivo. Se usa en ScriptableObjects o serializado en encuentros.
    /// </summary>
    [System.Serializable]
    public class ObjectiveDefinition
    {
        [Header("Identidad")]
        public string objectiveId = "";
        public string displayName = "";
        [TextArea] public string description = "";

        [Header("Tipo y parametros")]
        public ObjectiveType type = ObjectiveType.None;
        public int targetCount = 1;           // Cantidad objetivo (enemigos, items, etc.)
        public float targetTime = 0f;         // Tiempo objetivo (segundos) para objetivos temporales
        public string targetTag = "";         // Tag opcional para filtrar (Enemy, Interactable, etc.)
        public Vector3 targetPosition;        // Posicion objetivo (para Reach, Investigate)
        public float targetRadius = 2f;       // Radio de aceptacion para posiciones
        public GameObject targetObject;       // Objeto especifico (para Activate, Destroy, etc.)

        [Header("Configuracion")]
        public bool isOptional = false;       // Objetivo opcional (no bloquea victoria)
        public bool showOnHud = true;         // Mostrar en HUD
        public int priority = 0;              // Prioridad de visualizacion
        public string[] dependsOn = new string[0]; // IDs de objetivos que deben completarse antes

        [Header("Recompensas (opcional, para integracion futura)")]
        public int xpReward = 0;
        public string[] unlocks = new string[0]; // IDs de contenido que desbloquea
    }

    /// <summary>
    /// Instancia runtime de un objetivo. Mantiene estado y progreso.
    /// </summary>
    [System.Serializable]
    public class Objective
    {
        public ObjectiveDefinition Definition => _definition;
        public ObjectiveState State { get; private set; } = ObjectiveState.Inactive;
        public int CurrentProgress { get; private set; } = 0;
        public float CurrentTime { get; private set; } = 0f;
        public float Progress01 => _definition.targetCount > 0 ? Mathf.Clamp01((float)CurrentProgress / _definition.targetCount) : 0f;
        public float TimeProgress01 => _definition.targetTime > 0f ? Mathf.Clamp01(CurrentTime / _definition.targetTime) : 0f;

        private ObjectiveDefinition _definition;
        private bool _initialized;

        public event Action<Objective> OnStateChanged;
        public event Action<Objective> OnProgressChanged;

        public void Initialize(ObjectiveDefinition definition)
        {
            _definition = definition;
            _initialized = true;
            State = ObjectiveState.Inactive;
            CurrentProgress = 0;
            CurrentTime = 0f;
        }

        public void Activate()
        {
            if (!_initialized || State != ObjectiveState.Inactive) return;
            State = ObjectiveState.Active;
            OnStateChanged?.Invoke(this);
        }

        public void AddProgress(int amount = 1)
        {
            if (State != ObjectiveState.Active) return;
            CurrentProgress = Mathf.Min(_definition.targetCount, CurrentProgress + amount);
            OnProgressChanged?.Invoke(this);
            CheckCompletion();
        }

        public void AddTime(float deltaTime)
        {
            if (State != ObjectiveState.Active) return;
            CurrentTime += deltaTime;
            OnProgressChanged?.Invoke(this);
            if (_definition.targetTime > 0f && CurrentTime >= _definition.targetTime)
                Complete();
        }

        public void SetProgress(int value)
        {
            if (State != ObjectiveState.Active) return;
            CurrentProgress = Mathf.Clamp(value, 0, _definition.targetCount);
            OnProgressChanged?.Invoke(this);
            CheckCompletion();
        }

        public void Complete()
        {
            if (State == ObjectiveState.Completed || State == ObjectiveState.Failed) return;
            State = ObjectiveState.Completed;
            CurrentProgress = _definition.targetCount;
            CurrentTime = _definition.targetTime;
            OnStateChanged?.Invoke(this);
            OnProgressChanged?.Invoke(this);
        }

        public void Fail()
        {
            if (State == ObjectiveState.Completed || State == ObjectiveState.Failed) return;
            State = ObjectiveState.Failed;
            OnStateChanged?.Invoke(this);
        }

        public void Reset()
        {
            State = ObjectiveState.Inactive;
            CurrentProgress = 0;
            CurrentTime = 0f;
            OnStateChanged?.Invoke(this);
            OnProgressChanged?.Invoke(this);
        }

        private void CheckCompletion()
        {
            bool countMet = _definition.targetCount <= 0 || CurrentProgress >= _definition.targetCount;
            bool timeMet = _definition.targetTime <= 0f || CurrentTime >= _definition.targetTime;

            if (countMet && timeMet)
                Complete();
        }

        public bool AreDependenciesMet(Objective[] allObjectives)
        {
            if (_definition.dependsOn == null || _definition.dependsOn.Length == 0) return true;
            foreach (string depId in _definition.dependsOn)
            {
                Objective dep = System.Array.Find(allObjectives, o => o._definition.objectiveId == depId);
                if (dep == null || dep.State != ObjectiveState.Completed) return false;
            }
            return true;
        }
    }
}