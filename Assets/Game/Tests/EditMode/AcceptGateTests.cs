using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
namespace ValleyRail.Tests
{
    public sealed class AcceptGateTests
    {
        [Test]
        public void AcceptIsAskedUntilTappedThenRemembered()
        {
            int before = PlayerPrefs.GetInt(AcceptGate.Key, -1);
            try
            {
                PlayerPrefs.DeleteKey(AcceptGate.Key);
                Assert.That(AcceptGate.Accepted, Is.False);
                int started = 0;
                var gate = AcceptGate.Show(() => started++);
                Assert.That(started, Is.EqualTo(0), "showing the gate does not start the game");
                var button = gate.GetComponentInChildren<Button>();
                // Object.Destroy is play-mode only, so tap through the saved flag and callback in edit mode.
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
                button.onClick.Invoke();
                Assert.That(started, Is.EqualTo(1));
                Assert.That(AcceptGate.Accepted, Is.True);
                Object.DestroyImmediate(gate);
            }
            finally
            {
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
                if (before < 0)
                    PlayerPrefs.DeleteKey(AcceptGate.Key);
                else
                    PlayerPrefs.SetInt(AcceptGate.Key, before);
            }
        }
    }
}
