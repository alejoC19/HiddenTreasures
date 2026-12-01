using System;

namespace HuesoOxido.Core
{
    public enum TutorialStep { Move, Detector, Dig, Find, Backpack, Door, Sell, Done }

    /// <summary>
    /// Tutorial guiado de la primera partida: una lista corta de pasos que avanzan solos cuando el jugador hace lo que se le pide
    /// (caminar, elegir el detector, cavar, recoger, abrir la mochila, entrar a la casilla y vender). Se puede saltar. Logica pura.
    /// </summary>
    public sealed class TutorialModel
    {
        public const int Total = (int)TutorialStep.Done;       // pasos que cuentan (sin "Done")

        public TutorialStep Current { get; private set; } = TutorialStep.Done;
        public bool Active => Current != TutorialStep.Done;
        public event Action Changed;

        public int Number => Math.Min(Total, (int)Current + 1);

        public void Start() { Current = TutorialStep.Move; Changed?.Invoke(); }

        /// <summary>Carga lo guardado: 0 (guardado viejo) o 99 = terminado; 1..7 = ese paso.</summary>
        public void Restore(int stage)
        {
            Current = stage <= 0 || stage > Total ? TutorialStep.Done : (TutorialStep)(stage - 1);
            Changed?.Invoke();
        }

        public int StageForSave => Active ? (int)Current + 1 : 99;

        public void Skip() { if (!Active) return; Current = TutorialStep.Done; Changed?.Invoke(); }

        /// <summary>El jugador hizo algo: si es lo que pide el paso actual, pasa al siguiente. Devuelve true si avanzo.</summary>
        public bool Report(TutorialStep did)
        {
            if (!Active || did != Current) return false;
            Current = (TutorialStep)((int)Current + 1);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Texto de ayuda del paso. <paramref name="detectorKey"/> es el numero de la tecla donde esta el detector.</summary>
        public static string Hint(TutorialStep s, int detectorKey)
        {
            switch (s)
            {
                case TutorialStep.Move: return "Caminá con WASD. Con Shift corrés y con C te agachás.";
                case TutorialStep.Detector: return "Sacá el detector: apretá la tecla " + detectorKey + " (o mantené Q y elegilo en la rueda).";
                case TutorialStep.Dig: return "Caminá despacio con el detector: el pitido sube cuando hay algo. Cuando suene fuerte, mantené el clic para cavar.";
                case TutorialStep.Find: return "Seguí cavando hasta sacar la pieza y recogela con E.";
                case TutorialStep.Backpack: return "Abrí la mochila con Tab para ver lo que encontraste.";
                case TutorialStep.Door: return "Volvé al campamento y entrá a la casilla (E en la puerta, del lado este).";
                case TutorialStep.Sell: return "Adentro, en la mesa, vendé tus hallazgos. Con ese dinero comprás cosas y subís la casa.";
                default: return "";
            }
        }
    }
}
