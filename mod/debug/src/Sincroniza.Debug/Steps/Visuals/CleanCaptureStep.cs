using System.Linq;
using Sincroniza.Client.Diagnostics;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Leaves only what a player sees, for captures shown outside the project: stops the flight recorder, which
    /// hides its orange rim, and hides the Modding API's version text in the menus.
    /// </summary>
    public sealed class CleanCaptureStep : IStep
    {
        public string Description => "hide the recorder rim and the API version text";

        public void Start()
        {
            if (FlightRecorder.Current != null) FlightRecorder.Current.Collecting = false;
        }

        public StepResult Poll()
        {
            // The API draws the text from a component it creates itself, so it is found by name.
            var drawers = Resources.FindObjectsOfTypeAll<MonoBehaviour>().Where(b => b.GetType().Name == "ModVersionDraw").ToList();
            drawers.ForEach(b => b.enabled = false);
            return StepResult.Succeeded($"{drawers.Count} version drawers hidden");
        }
    }
}
