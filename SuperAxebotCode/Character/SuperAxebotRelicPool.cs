using BaseLib.Abstracts;
using SuperAxebot.SuperAxebotCode.Extensions;
using Godot;

namespace SuperAxebot.SuperAxebotCode.Character;

public class SuperAxebotRelicPool : CustomRelicPoolModel
{
    public override Color LabOutlineColor => AxebotCharacter.Color;

    public override string BigEnergyIconPath => "charui/big_energy.png".ImagePath();
    public override string TextEnergyIconPath => "charui/text_energy.png".ImagePath();
}