namespace Content.Shared._Sirius.Sound;

[Serializable, NetSerializable]
public sealed class HideAggroIconEvent : EntityEventArgs
{
    public bool Hide;
}
