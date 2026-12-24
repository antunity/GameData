namespace antunity.GameData.Tests
{
    /// <summary>In a file of its own, so that Unity can save it as an asset.</summary>
    internal class DropdownAsset : GameDataAsset<uint, DropdownInfo>
    {
        public void Set(uint index) => this.index = index;
    }

    [System.Serializable]
    internal struct DropdownInfo : ICopyable<DropdownInfo>
    {
        public DropdownInfo Copy() => this;
    }
}
