// How a round ended. None = still playing.
public enum RoundResult
{
    None,
    GrannyWon,    // the Prisoner was killed
    PrisonerWon,  // the Prisoner walked out of the front door
    TimeUp        // the 5 minutes ran out: nobody wins
}
