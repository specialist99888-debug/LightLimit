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
    [Serializable] public sealed class WorldDefinition
    {
        public string id;
        public int form;
        public double seedPrice, mass;
        public WorldDefinition(string id,int form,double price,double mass)
        { this.id=id; this.form=form; seedPrice=price; this.mass=mass; }
    }
    [CreateAssetMenu(menuName = "LightLimit/Balance")]
    public sealed class BalanceConfig : ScriptableObject
    {
        public string revision = "observatory-v2";
        public FormDefinition[] forms = {
            new FormDefinition("dust",0,0,1), new FormDefinition("core",1800,600,2),
            new FormDefinition("ring",42000,12000,4), new FormDefinition("binary",1700000,440000,8),
            new FormDefinition("pulsar",65000000,19000000,16),
            new FormDefinition("disk",2.4e11,2e10,160), new FormDefinition("system",6.5e11,1.3e11,900),
            new FormDefinition("cluster",1.6e13,3.6e12,12000), new FormDefinition("proto",4e14,8e13,100000),
            new FormDefinition("galaxy",1.44e16,3e15,1500000), new FormDefinition("group",4.8e17,9.6e16,8000000) };
        public int[] requiredWorlds = { 0,0,0,0,0,1,3,4,5,6,6 };
        public double finalMass = 2.4e18;
        public WorldDefinition[] worlds = {
            new WorldDefinition("cinder",0,240,800), new WorldDefinition("pelagos",1,2200,12000),
            new WorldDefinition("vesper",1,4500,20000), new WorldDefinition("zephyr",2,65000,370000),
            new WorldDefinition("ochre",5,5.5e10,1.8e11), new WorldDefinition("noctis",7,3e12,1.4e13) };
        public GeneratorDefinition[] generators = {
            new GeneratorDefinition("collector",0,12,.6), new GeneratorDefinition("drone",1,180,6),
            new GeneratorDefinition("node",2,2400,52), new GeneratorDefinition("mirror",3,32000,440),
            new GeneratorDefinition("relay",4,520000,3600) };
        public ProjectDefinition[] projects = {
            new ProjectDefinition("archive",350,45,1.4,1), new ProjectDefinition("network",650,60,1,1.2) };
        public int generatorCap = 100, amplifierCap = 50;
        public double generatorGrowth = 1.18, amplifierPrice = 28, amplifierGrowth = 1.60;
        public double baseTap = 1, amplifierTap = 1;
        public int[] milestoneLevels = { 10, 25, 40, 55, 70, 85, 100 };
        public double[] milestoneFactors = { 1.5, 2.25, 3, 4, 5, 6.5, 8 };
        public double nearDroneBonus = 1.30, outerTapBonus = 1.35;
        public double[] channelTap = { 1.70, 1.15, .85 }, channelPassive = { .85, 1.15, 1.35 };
        public double chargePerTap = 8, chargePerSecond = 1, chargeMax = 100, dischargeSeconds = 12;
        public double imprintRequired = 240000000000, imprintBonus = .20;
        public int[] memorySteps = { 1, 2, 4, 7, 11, 16, 24, 36 };
        public double offlineHours = 8, offlineEfficiency = .65, autosaveSeconds = 15;
        public double maxPulsesPerSecond = 8, holdPulsesPerSecond = 4;

        // Three consecutive modules per branch: habitat, solar wing, docking arm.
        public double[] modulePrices = { 48, 1200, 36000, 800, 28000, 950000, 4000, 260000, 18000000 };
        public int[] moduleForms = { 0, 1, 2, 1, 2, 3, 1, 3, 4 };
        public int[] moduleImprints = { 0, 0, 0, 1, 1, 2, 1, 2, 3 };
        public double habitatIncome = 1, solarBonus = .15, dockHours = 2;
        public int[] surveySeconds = { 360, 7200, 36000, 86400, 43200, 64800, 129600 };
    }
}
