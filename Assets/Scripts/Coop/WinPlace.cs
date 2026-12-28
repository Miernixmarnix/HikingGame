using UnityEngine;

// The rocks that close the end of the climb: who hikes alone wins there, and two hikers when both stand there (WinScene). The
// border there adds this to itself. It happens once in a hike, and the save remembers it in its list of what is done. Alone
// in a hike together, while the friend isn't there, is something else: they can still win together after that.
public class WinPlace : MonoBehaviour
{
    public const string Once = "WonTogether", OnceAlone = "WonAlone";

    private const float Begins = 1.9f, Ends = 3.6f, Behind = 3f, High = 5f;   // meters before the border
    private const float LineComesFirst = 1.1f, NoteAgain = 25f, AloneAfter = 12f, LoadsWithin = 40f;

    private ThoughtBorder border;
    private PlayerMovement player;
    private SaveSystem saves;
    private float since, nextNote, wasTogether = -1000f;
    private bool inside, told, checkedHost;

    private void Start()
    {
        border = GetComponent<ThoughtBorder>();
        player = FindAnyObjectByType<PlayerMovement>();
        saves = FindAnyObjectByType<SaveSystem>();
    }

    private void Update()
    {
        if (player == null || saves == null || !saves.IsLoaded || WinScene.IsOn || StartMenu.IsOpen) return;
        CoopSettings settings = CoopSettings.Current;
        if (CoopGame.IsGuest && CoopGame.WinNow)
        {
            CoopGame.EndWin();
            Win(true);
            return;
        }
        if (CoopGame.HostHasWon && !checkedHost)
        {
            // Somebody who joins later doesn't wait for something that was already there.
            checkedHost = true;
            saves.SetObjectiveDone(Once);
        }
        bool together = CoopGame.IsConnected && CoopGame.IsFriendHere, alone = !CoopGame.IsConnected && settings.alsoAlone;
        if (CoopGame.IsConnected) wasTogether = Time.time;
        else if (Time.time < wasTogether + AloneAfter) return; // perhaps he comes right back
        if (!together && !alone || saves.IsObjectiveDone(Once) || alone && saves.IsObjectiveDone(OnceAlone))
        {
            told = inside = false;
            return;
        }

        Vector3 spot = transform.InverseTransformPoint(player.transform.position);
        float left = -spot.z;
        if (left < LoadsWithin && settings.song != null && settings.song.loadState == AudioDataLoadState.Unloaded) settings.song.LoadAudioData();
        bool near = left > -Behind && left < (inside ? Ends : Begins) && Mathf.Abs(spot.x) < border.width * 0.5f + 0.5f && Mathf.Abs(spot.y) < High;
        if (near && !inside) since = Time.time;
        inside = near;

        // First what he says there, and only then this.
        PlayerThoughts thoughts = PlayerThoughts.Of(player);
        bool quiet = !thoughts.IsSpeaking && thoughts.Shown == null;
        bool ready = inside && player.IsGrounded && !PauseMenu.IsPaused && (told || quiet && Time.time > since + LineComesFirst);
        if (alone)
        {
            if (ready) Win(false);
            return;
        }
        if (ready != told)
        {
            told = ready;
            CoopGame.TellAtTop(ready);
            if (ready && !CoopGame.FriendAtTop && Time.time > nextNote)
            {
                nextNote = Time.time + NoteAgain;
                CoopNote.Show("Waiting for your friend.");
            }
        }
        if (told && quiet && CoopGame.IsHost && CoopGame.FriendAtTop)
        {
            CoopGame.Win();
            Win(true, CoopGame.RoundTrip * 0.0005f); // the friend hears it a moment later
        }
    }

    private void Win(bool together, float after = 0f)
    {
        told = inside = false;
        saves.SetObjectiveDone(together ? Once : OnceAlone);
        WinScene.Begin(transform, player, together, after);
    }
}
