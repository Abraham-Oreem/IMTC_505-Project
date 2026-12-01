public enum Hand { Left, Right }
public enum ClubID
{
    Cornhole = 0,
    TableTennis = 1,
    Motorsport = 3,
    Archery = 4,
    IceCream = 6
}

public enum SoundID
{
    CourtyardAmbience = 0,
    WorldReveal = 1,
    RoomSad = 2,
    RoomHappy = 3,
    BookPortal = 4,
    PlayerPaddleHit = 5,
    OpponentPaddleHit = 6,
    BallHitNet = 7,
    Grab = 9,
    ServePress = 10,
    PanelOpen = 11,
    PanelClose = 12,
    NextStep = 13,
    Miss = 14,
    ClubComplete = 15,
    BagHitBoard = 16,
    Throw = 17,
    ItemReturn = 18,
    BowDraw = 19,
    BowRelease = 20,
    ArrowHit = 21,
    ArrowFlight = 22,
    Bullseye = 23
}

public enum ClubState
{
    Idle,
    Intro,
    Instructions,
    Active,
    Complete
}