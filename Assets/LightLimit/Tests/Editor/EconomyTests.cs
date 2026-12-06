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
        [TestCase(9,1)][TestCase(10,1.5)][TestCase(24,1.5)][TestCase(25,2.25)][TestCase(100,2.25)]
        public void MilestonesApplyAtExactBoundaries(int level,double factor)=>Assert.That(e.Milestone(level),Is.EqualTo(factor));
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
