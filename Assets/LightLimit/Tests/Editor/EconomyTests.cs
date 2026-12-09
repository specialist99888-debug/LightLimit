using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace LightLimit.Tests
{
    public sealed class EconomyTests
    {
        BalanceConfig b; Economy e; GameState s;string dir;
        [SetUp] public void Setup(){b=ScriptableObject.CreateInstance<BalanceConfig>();e=new Economy(b);s=GameState.Fresh(b,100000);dir=Path.Combine(Path.GetTempPath(),"LightLimit-test-"+Guid.NewGuid());}
        [TearDown] public void Cleanup(){UnityEngine.Object.DestroyImmediate(b);if(Directory.Exists(dir))Directory.Delete(dir,true);}
        void Funds(double amount){s.wallet=s.earned=amount;}
        [TestCase(0)][TestCase(9)][TestCase(24)][TestCase(90)]
        public void TenUsesSumOfIndividuallyRoundedPrices(int level)
        {Funds(1e14);s.generators[0].level=level;double sum=0;for(int i=0;i<10;i++)sum+=Math.Ceiling(12*Math.Pow(1.18,level+i));var q=e.Quote(s,"collector",BuyMode.Ten);Assert.That(q.price,Is.EqualTo(sum));Assert.That(q.count,Is.EqualTo(10));}
        [Test] public void InsufficientFundsNeverChangesLevelOrWallet()
        {Funds(11.999);Assert.That(e.Buy(s,"collector",BuyMode.One),Is.False);Assert.That(s.Level("collector"),Is.Zero);Assert.That(s.wallet,Is.EqualTo(11.999));}
        [Test] public void MaxBuysOnlyAffordableLevels()
        {Funds(27);var q=e.Quote(s,"collector",BuyMode.Max);Assert.That(q.count,Is.EqualTo(2));Assert.That(q.price,Is.EqualTo(27));Assert.That(e.Buy(s,"collector",BuyMode.Max),Is.True);Assert.That(s.wallet,Is.Zero);Assert.That(e.Buy(s,"collector",BuyMode.One),Is.False);}
        [Test] public void TenDoesNotPartiallyBuyAtCap()
        {Funds(1e15);s.generators[0].level=95;Assert.That(e.Buy(s,"collector",BuyMode.Ten),Is.False);Assert.That(e.Buy(s,"collector",BuyMode.Max),Is.True);Assert.That(s.Level("collector"),Is.EqualTo(100));Assert.That(e.Buy(s,"collector",BuyMode.One),Is.False);}
        [TestCase(9,1)][TestCase(10,1.5)][TestCase(24,1.5)][TestCase(25,2.25)][TestCase(39,2.25)][TestCase(40,3)][TestCase(55,4)][TestCase(70,5)][TestCase(85,6.5)][TestCase(99,6.5)][TestCase(100,8)]
        public void MilestonesApplyAtExactBoundaries(int level,double factor)=>Assert.That(e.Milestone(level),Is.EqualTo(factor));
        [Test] public void BulkPurchaseCrossesDisplayedThresholdWithQuotedGain()
        {
            s.generators[0].level=38;
            Funds(1e14);
            double before=e.Passive(s);
            Assert.That(e.NextMilestone(38),Is.EqualTo(40));
            var quote=e.Quote(s,"collector",BuyMode.Ten);
            Assert.That(e.Buy(s,"collector",BuyMode.Ten),Is.True);
            Assert.That(e.Passive(s)-before,Is.EqualTo(quote.gain).Within(1e-8));
            Assert.That(e.NextMilestone(48),Is.EqualTo(55));
            Assert.That(e.NextMilestone(100),Is.Zero);
        }
        [Test] public void ReturningCrewUnlocksPermanentEquipmentOnThreeNewRoutes()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            var state=game.State;
            state.dock=state.habitat=3;state.discoveries=4;state.generators[0].level=40;
            long now=100000;
            double initial=game.Economy.GeneratorIncome(state,b.generators[0]);
            for(int route=4;route<7;route++)
            {
                Assert.That(game.DispatchSurvey(route,now),Is.True);
                now+=b.surveySeconds[route];
                game=new GameSession(b,new SaveStore(dir,b));game.Load(now);
                Assert.That(game.ReceiveSurvey(route,now-1),Is.False);
                Assert.That(game.ReceiveSurvey(route,now),Is.True);
                Assert.That(game.ReceiveSurvey(route,now),Is.False);
                Assert.That(new Offline(b).Apply(game.State.Copy(),now+86400).creditedSeconds,Is.EqualTo(12*3600));
                double burst=game.Economy.Passive(game.State)*b.dischargeSeconds*(route>=5?1.25:1);
                Assert.That(game.Economy.DischargeYield(game.State),Is.EqualTo(burst).Within(1e-8));
                Assert.That(game.Economy.GeneratorIncome(game.State,b.generators[0]),Is.EqualTo(initial*(route==6?1.1:1)).Within(1e-8));
            }
            Assert.That(game.DispatchSurvey(7,now),Is.False);
        }
        [Test] public void PulseSeriesDoublesOnlyLiveProductionAndExpiresMidStep()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            game.State.generators[0].level=10;
            for(int i=0;i<GameSession.BurstPulses;i++)game.Pulse(i*.25);
            double normal=e.Passive(game.State),previous=game.State.wallet;
            Assert.That(game.CurrentIncome,Is.EqualTo(2*normal));
            Assert.That(e.Snapshot(game.State).passive,Is.EqualTo(normal));
            game.Advance(15,100015);
            Assert.That(game.State.wallet-previous,Is.EqualTo(normal*27).Within(.00001));
            Assert.That(game.BurstLeft,Is.Zero);
            Assert.That(game.RecoveryLeft,Is.EqualTo(15));
            game.Pulse(16);Assert.That(game.Streak,Is.Zero);
            game.Advance(15,100030);game.Pulse(32);game.Pulse(34);
            Assert.That(game.Streak,Is.EqualTo(1));
        }
        [Test] public void ResonatorTuningSurvivesImprintsAndOldProfilesStartAtBaseDuration()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            Assert.That(game.BurstSeconds,Is.EqualTo(12));
            game.State.tunedSeries=29;game.State.generators[0].level=1;
            for(int i=0;i<8;i++)game.Pulse(i*.25);
            Assert.That(game.BurstLeft,Is.EqualTo(14));
            game.State.form=4;Economy.Credit(game.State,b.imprintRequired);
            Assert.That(game.Imprint(0,100001),Is.True);
            Assert.That(game.State.tunedSeries,Is.EqualTo(30));
            Assert.That(game.BurstLeft,Is.Zero);
        }
        [Test] public void EvolutionKeepsGeneratorsAndUsesOnlyCurrentForm()
        {Funds(100000);s.generators[0].level=10;var evolution=new Evolution(b);Assert.That(evolution.Evolve(s,0,100001),Is.True);Assert.That(evolution.Evolve(s,0,100001),Is.False);Assert.That(s.Level("collector"),Is.EqualTo(10));Assert.That(e.Passive(s),Is.EqualTo(18));Assert.That(s.earned,Is.EqualTo(100000));Assert.That(evolution.Evolve(s,1,100002),Is.True);Assert.That(e.Passive(s),Is.EqualTo(36));}
        [Test] public void BothEvolutionRequirementsAreNecessary()
        {s.wallet=59;s.earned=1000;var v=new Evolution(b);Assert.That(v.CanEvolve(s),Is.False);s.wallet=60;s.earned=179;Assert.That(v.CanEvolve(s),Is.False);}
        [Test] public void OrbitAffectsOnlyDronesAndOuterTap()
        {s.form=2;s.generators[0].level=1;s.generators[1].level=1;double near=e.Passive(s);s.orbit=1;Assert.That(near-e.Passive(s),Is.EqualTo(6*.3*4).Within(1e-8));Assert.That(e.Tap(s),Is.EqualTo(4*1.35));}
        [Test] public void OfflineSplitsProjectCompletionAndNeverGivesCharge()
        {s.activeProject="network";s.projectEndUtc=100030;s.snapshot.passive=10;s.snapshot.afterProject=12;s.charge=8;var r=new Offline(b).Apply(s,100100);Assert.That(r.income,Is.EqualTo((30*10+70*12)*.65).Within(1e-8));Assert.That(s.completedProjects,Does.Contain("network"));Assert.That(s.charge,Is.EqualTo(8));double wallet=s.wallet;new Offline(b).Apply(s,100100);Assert.That(s.wallet,Is.EqualTo(wallet));}
        [Test] public void ConstructionFinishesBeyondIncomeCap()
        {s.activeProject="network";s.projectEndUtc=100000+9*3600;s.snapshot.passive=10;s.snapshot.afterProject=12;var r=new Offline(b).Apply(s,100000+10*3600);Assert.That(r.income,Is.EqualTo(8*3600*10*.65));Assert.That(r.projectCompleted,Is.True);}
        [Test] public void ClockBackDoesNotMoveMarker()
        {s.snapshot.passive=10;var r=new Offline(b).Apply(s,99990);Assert.That(r.clockBack,Is.True);Assert.That(s.lastUtc,Is.EqualTo(100000));Assert.That(s.wallet,Is.Zero);}
        [Test] public void DischargeAndDuplicateConfirmationPersistExactlyOnce()
        {var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);game.State.form=4;game.State.charge=100;game.State.generators[0].level=1;double reward=e.Passive(game.State)*b.dischargeSeconds;Assert.That(game.Discharge(100001),Is.True);Assert.That(game.Discharge(100001),Is.False);var loaded=new GameSession(b,new SaveStore(dir,b));loaded.Load(100001);Assert.That(loaded.State.wallet,Is.EqualTo(reward));Assert.That(loaded.State.charge,Is.Zero);}
        [Test] public void ImprintIsAtomicAndKeepsJournalAndSettings()
        {var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);var n=game.State;n.form=4;n.wallet=n.earned=b.imprintRequired;n.settings.reducedEffects=true;n.completedProjects.Add("archive");n.charge=80;n.generators[0].level=25;Assert.That(game.Imprint(0,100001),Is.True);Assert.That(game.Imprint(0,100001),Is.False);var loaded=new GameSession(b,new SaveStore(dir,b));loaded.Load(100001);n=loaded.State;Assert.That(n.imprints,Is.EqualTo(1));Assert.That(n.form,Is.Zero);Assert.That(n.wallet,Is.Zero);Assert.That(n.earned,Is.Zero);Assert.That(n.charge,Is.Zero);Assert.That(n.Level("collector"),Is.Zero);Assert.That(n.completedProjects,Is.Empty);Assert.That(n.settings.reducedEffects,Is.True);Assert.That(e.Permanent(n),Is.EqualTo(1.2));Assert.That(n.journal.Exists(j=>j.id=="imprint"),Is.True);}
        [Test] public void CorruptPrimaryOffersValidatedBackup()
        {var store=new SaveStore(dir,b);Assert.That(store.Write(s),Is.True);Funds(123);Assert.That(store.Write(s),Is.True);File.WriteAllText(Path.Combine(dir,"universe-v1.json"),"broken");Assert.That(store.Load(out var backup),Is.EqualTo(LoadKind.BackupAvailable));Assert.That(backup.wallet,Is.Zero);}
        [Test] public void ModulesCheckGatesAndPersistThroughSaveAndImprint()
        {
            var game = new GameSession(b, new SaveStore(dir, b));
            game.Load(100000);
            Assert.That(game.InstallModule(0, 0, 100000), Is.False);
            Economy.Credit(game.State, b.imprintRequired);
            Assert.That(game.InstallModule(1, 0, 100000), Is.False);
            Assert.That(game.InstallModule(0, 0, 100000), Is.True);
            Assert.That(game.InstallModule(0, 0, 100000), Is.False);
            Assert.That(game.InstallModule(0, 1, 100000), Is.False);
            game.State.form = 4;
            Assert.That(game.InstallModule(0, 1, 100000), Is.True);
            Assert.That(game.InstallModule(0, 2, 100000), Is.True);
            Assert.That(game.InstallModule(2, 0, 100000), Is.False);
            Assert.That(game.Imprint(0, 100001), Is.True);
            var reload = new GameSession(b, new SaveStore(dir, b));
            Assert.That(reload.Load(100002), Is.EqualTo(LoadKind.Primary));
            Assert.That(reload.State.habitat, Is.EqualTo(3));
            Assert.That(reload.Economy.Passive(reload.State), Is.EqualTo(b.habitatIncome));
        }
        [Test] public void CompletedStationAppliesToGeneratorsAndOfflineWindow()
        {
            s.habitat = s.solar = s.dock = 3;
            s.generators[0].level = 1;
            s.activeProject = "network";
            s.projectEndUtc = 100060;
            s.snapshot = e.Snapshot(s);
            double generator = b.generators[0].rate * (1 + b.solarBonus);
            double before = b.habitatIncome + generator;
            double after = b.habitatIncome + generator * 1.2;
            Assert.That(s.snapshot.passive, Is.EqualTo(before).Within(1e-8));
            var award = new Offline(b).Apply(s, 100000 + 20 * 3600);
            Assert.That(award.creditedSeconds, Is.EqualTo(36000));
            Assert.That(award.income, Is.EqualTo((before * 60 + after * 35940) * b.offlineEfficiency).Within(1e-6));
        }
        [Test] public void SurveySurvivesImprintAndPaysOneDiscoveryAfterReturn()
        {
            var game = new GameSession(b,new SaveStore(dir,b));
            game.Load(100000);
            Assert.That(game.DispatchSurvey(0,100000), Is.False);
            game.State.dock = game.State.habitat = 3;
            Assert.That(game.DispatchSurvey(0,100000), Is.True);
            Assert.That(game.DispatchSurvey(0,100000), Is.False);
            Assert.That(game.ReceiveSurvey(0,99900), Is.False);
            game.State.form = 4;
            Economy.Credit(game.State,b.imprintRequired);
            Assert.That(game.Imprint(0,100001), Is.True);
            var reopened = new GameSession(b,new SaveStore(dir,b));
            reopened.Load(100360);
            Assert.That(reopened.ReceiveSurvey(0,100359), Is.False);
            Assert.That(reopened.ReceiveSurvey(0,100360), Is.True);
            Assert.That(reopened.ReceiveSurvey(0,100360), Is.False);
            Assert.That(reopened.DispatchSurvey(0,100361), Is.False);
            Assert.That(reopened.DispatchSurvey(1,100361), Is.True);
        }
        [Test] public void SeedUsesNewEarnedMassAndSettlementCannotRepeat()
        {
            var game = new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            Economy.Credit(game.State,2500);
            Assert.That(game.SeedWorld(1,100000),Is.False);
            Assert.That(game.SeedWorld(0,100000),Is.True);
            Assert.That(game.SeedWorld(0,100000),Is.False);
            Assert.That(game.SettleWorld(0,100001),Is.False);
            Economy.Credit(game.State,400);
            Assert.That(game.State.Accretion,Is.EqualTo(.5));
            Assert.That(game.Buy("collector",BuyMode.One,100002),Is.True);
            Assert.That(game.State.Accretion,Is.EqualTo(.5));
            var reopened=new GameSession(b,new SaveStore(dir,b));reopened.Load(100003);
            Economy.Credit(reopened.State,400);
            Assert.That(reopened.SettleWorld(0,100003),Is.True);
            Assert.That(reopened.SettleWorld(0,100003),Is.False);
            Assert.That(reopened.Economy.Tap(reopened.State),Is.EqualTo(1.15));
        }
        [Test] public void PulsarOffersBothPathsAndKeepsFinishedPlanetsOnImprint()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            var n=game.State;n.form=4;Economy.Credit(n,b.imprintRequired);
            Assert.That(game.Evolution.CanImprint(n),Is.True);
            Assert.That(game.Evolution.CanEvolve(n),Is.False);
            n.worldMask=1;
            Assert.That(game.Evolve(4,100001),Is.True);
            Assert.That(game.SeedWorld(1,100002),Is.True);
            Assert.That(game.Imprint(0,100003),Is.True);
            Assert.That(game.State.HasWorld(0),Is.True);
            Assert.That(game.State.seed,Is.Zero);
        }
        [Test] public void AutomatedWorldAndDischargeOperateAfterPulsar()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            var n=game.State;n.form=6;n.worldMask=12;n.autoOrbit=n.autoDischarge=true;
            n.generators[0].level=1;Economy.Credit(n,300);
            Assert.That(game.SeedWorld(0,100000),Is.True);
            Economy.Credit(game.State,b.worlds[0].mass);
            game.State.charge=b.chargeMax;double old=game.State.earned;
            game.Advance(.25,100001);
            Assert.That(game.State.HasWorld(0),Is.True);
            Assert.That(game.State.charge,Is.Zero);
            Assert.That(game.State.earned,Is.GreaterThan(old+game.Economy.Passive(game.State)*10));
        }
        [Test] public void AutomaticInvestmentLeavesEvolutionPriceInWallet()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            game.State.form=7;game.State.autoInvest=true;
            double reserve=b.forms[8].price;
            Economy.Credit(game.State,reserve);
            Assert.That(game.InvestSurplus(100000),Is.False);
            Economy.Credit(game.State,10000);
            Assert.That(game.InvestSurplus(100001),Is.True);
            Assert.That(game.State.wallet,Is.GreaterThanOrEqualTo(reserve));
        }
        [Test] public void MissingStationInPreviousSaveStartsWithAnEmptyYard()
        {
            string legacy = JsonUtility.ToJson(s);
            foreach (string key in new[] { "habitat", "solar", "dock" })
                legacy = legacy.Replace("\"" + key + "\":0,", "");
            var loaded = JsonUtility.FromJson<GameState>(legacy);
            Assert.That(StateValidation.Valid(loaded, b), Is.True);
            Assert.That(loaded.habitat + loaded.solar + loaded.dock, Is.Zero);
            loaded.dock = 4;
            Assert.That(StateValidation.Valid(loaded, b), Is.False);
        }
        [Test] public void InvalidNumbersAndLevelsAreRejected()
        {s.wallet=double.NaN;Assert.That(StateValidation.Valid(s,b),Is.False);s.wallet=0;s.generators[0].level=-1;Assert.That(StateValidation.Valid(s,b),Is.False);s.generators[0].level=101;Assert.That(StateValidation.Valid(s,b),Is.False);}
        [Test] public void BackupRecoveryPreservesOfflineMarkerUntilResume()
        {
            s.generators[0].level=1;s.snapshot=e.Snapshot(s);s.snapshot.passive=s.snapshot.afterProject=10;s.snapshot.balanceRevision="previous-balance";
            var store=new SaveStore(dir,b);Assert.That(store.Write(s),Is.True);
            Funds(12);Assert.That(store.Write(s),Is.True);File.WriteAllText(Path.Combine(dir,"universe-v1.json"),"broken");
            var game=new GameSession(b,store);Assert.That(game.Load(100100),Is.EqualTo(LoadKind.BackupAvailable));
            Assert.That(game.AcceptRecovery(100100),Is.True);Assert.That(game.State.lastUtc,Is.EqualTo(100000));
            var offline=game.Resume(100100);Assert.That(offline.income,Is.EqualTo(100*10*.65).Within(1e-8));
        }
        [Test] public void PulseRateLimitRejectsBurstAndPreservesFractions()
        {
            var game=new GameSession(b,new SaveStore(dir,b));game.Load(100000);
            Assert.That(game.Pulse(0),Is.True);Assert.That(game.Pulse(.124),Is.False);Assert.That(game.Pulse(.125),Is.True);
            Assert.That(game.State.wallet,Is.EqualTo(2));game.State.generators[0].level=1;
            game.Advance(.125,100000.125);Assert.That(game.State.earned,Is.EqualTo(2.075).Within(1e-8));
        }
        [Test] public void FailedDiskTransactionDoesNotGrantPurchase()
        {Directory.CreateDirectory(dir);string blocker=Path.Combine(dir,"file");File.WriteAllText(blocker,"block");var game=new GameSession(b,new SaveStore(blocker,b));game.Load(100000);game.State.wallet=game.State.earned=100;Assert.That(game.Buy("collector",BuyMode.One,100001),Is.False);Assert.That(game.State.wallet,Is.EqualTo(100));Assert.That(game.State.Level("collector"),Is.Zero);}
        [Test] public void FailedAutosaveSuspendsSimulationUntilExactSnapshotIsSaved()
        {
            Directory.CreateDirectory(dir);string blocker=Path.Combine(dir,"file");File.WriteAllText(blocker,"block");
            var game=new GameSession(b,new SaveStore(blocker,b));game.Load(100000);game.State.generators[0].level=1;
            game.Advance(1,100001);Assert.That(game.Save(100001),Is.False);Assert.That(game.Ready,Is.False);
            game.Advance(20,100021);Assert.That(game.State.wallet,Is.EqualTo(.6).Within(1e-8));
            File.Delete(blocker);Assert.That(game.RetrySave(100021),Is.True);Assert.That(game.Ready,Is.True);
            var loaded=new GameSession(b,new SaveStore(blocker,b));loaded.Load(100021);Assert.That(loaded.State.wallet,Is.EqualTo(.6).Within(1e-8));
        }
    }
}
