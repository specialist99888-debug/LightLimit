using System;
using UnityEngine;

namespace LightLimit
{
    [Serializable] public sealed class FormDefinition
    {
        public string id, nameKey, descriptionKey;
        public double earnedRequired, price, multiplier;
        public FormDefinition(string id, double earned, double price, double multiplier)
        { this.id = id; nameKey = "form." + id; descriptionKey = "lore." + id; earnedRequired = earned; this.price = price; this.multiplier = multiplier; }
    }
    [Serializable] public sealed class GeneratorDefinition
    {
        public string id, nameKey; public int unlockForm; public double firstPrice, rate;
        public GeneratorDefinition(string id, int form, double price, double rate)
        { this.id = id; nameKey = "generator." + id; unlockForm = form; firstPrice = price; this.rate = rate; }
    }
    [Serializable] public sealed class ProjectDefinition
    {
        public string id, nameKey; public double price, seconds, tapMultiplier = 1, passiveMultiplier = 1;
        public ProjectDefinition(string id, double price, double seconds, double tap, double passive)
        { this.id = id; nameKey = "project." + id; this.price = price; this.seconds = seconds; tapMultiplier = tap; passiveMultiplier = passive; }
    }
    [CreateAssetMenu(menuName = "LightLimit/Balance")]
    public sealed class BalanceConfig : ScriptableObject
    {
        public string revision = "long-cycle-v1";
        public FormDefinition[] forms = {
            new FormDefinition("dust",0,0,1), new FormDefinition("core",1800,600,2),
            new FormDefinition("ring",42000,12000,4), new FormDefinition("binary",1700000,440000,8),
            new FormDefinition("pulsar",65000000,19000000,16) };
        public GeneratorDefinition[] generators = {
            new GeneratorDefinition("collector",0,12,.6), new GeneratorDefinition("drone",1,180,6),
            new GeneratorDefinition("node",2,2400,52), new GeneratorDefinition("mirror",3,32000,440),
            new GeneratorDefinition("relay",4,520000,3600) };
        public ProjectDefinition[] projects = {
            new ProjectDefinition("archive",350,45,1.4,1), new ProjectDefinition("network",650,60,1,1.2) };
        public int generatorCap = 100, amplifierCap = 50;
        public double generatorGrowth = 1.18, amplifierPrice = 28, amplifierGrowth = 1.60;
        public double baseTap = 1, amplifierTap = 1, milestoneBonus = 1.5;
        public int milestoneOne = 10, milestoneTwo = 25;
        public double nearDroneBonus = 1.30, outerTapBonus = 1.35;
        public double[] channelTap = { 1.70, 1.15, .85 }, channelPassive = { .85, 1.15, 1.35 };
        public double chargePerTap = 8, chargePerSecond = 1, chargeMax = 100, dischargeSeconds = 12;
        public double imprintRequired = 40000000000, imprintBonus = .20;
        public int[] memorySteps = { 1, 2, 4, 7, 11, 16, 24, 36 };
        public double offlineHours = 8, offlineEfficiency = .65, autosaveSeconds = 15;
        public double maxPulsesPerSecond = 8, holdPulsesPerSecond = 4;
    }
}
