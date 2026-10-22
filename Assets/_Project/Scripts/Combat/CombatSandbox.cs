using UnityEngine;

namespace CyberShooter.Combat
{
    /// <summary>
    /// Marcador de escena: indica que el prototipo de combate debe montarse aqui.
    ///
    /// Motivacion: CombatBootstrap se ejecuta en TODAS las escenas al entrar en
    /// Play Mode. Sin marcador, la escena persistente del mundo abierto recibiria
    /// componentes de combate y una arena de pruebas que no le corresponden.
    ///
    /// Solo la escena de sandbox (SampleScene) lleva este componente.
    /// </summary>
    public class CombatSandbox : MonoBehaviour
    {
    }
}
