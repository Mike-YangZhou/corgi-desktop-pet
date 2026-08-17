namespace CorgiDesktopPet;

public sealed class PetSettings
{
    public double? Left { get; set; }
    public double? Top { get; set; }
    public PetSize Size { get; set; } = PetSize.Medium;
    public bool Topmost { get; set; } = true;
    public bool Paused { get; set; }
    public double Fullness { get; set; } = 60;
    public DateTime LastFullnessUpdateUtc { get; set; } = DateTime.UtcNow;
}

public enum PetSize { Small, Medium, Large }

public enum PetState
{
    Idle, Walking, Wagging, HeadTilt, Happy, Lying, Sleeping, Waking, Dragging,
    Sitting, Looking, Surprised, PlayingBow, Hopping, Scratching, Rolling, OfferingPaw, Shy, CurlNap,
    SmellingFood, Eating, Chewing, Licking
}

public enum FoodType { Kibble, Bone, Biscuit }
