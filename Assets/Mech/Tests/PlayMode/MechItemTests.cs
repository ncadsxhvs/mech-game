using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>The player's special items, used against the bot's mech in the real prototype scene.</summary>
    public sealed class MechItemTests
    {
        const string ScenePath = "Assets/Scenes/MechPrototype.unity";
        const string Stealth = "item.stealth", Flashbang = "item.flashbang", Regenerator = "item.regenerator";

        GameObject _player, _bot;
        MechInput _input;
        MechController _controller;
        MechTargeting _targeting, _botTargeting;
        MechItems _items;
        MechBlind _blind, _botBlind;
        Damageable _health, _botHealth;
        MechBotBrain _brain;
        MechHud _hud;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechPrototype", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            _bot = GameObject.Find("BotMech");
            _input = _player.GetComponent<MechInput>();
            _controller = _player.GetComponent<MechController>();
            _targeting = _player.GetComponent<MechTargeting>();
            _items = _player.GetComponent<MechItems>();
            _blind = _player.GetComponent<MechBlind>();
            _health = _player.GetComponent<Damageable>();
            _botTargeting = _bot.GetComponent<MechTargeting>();
            _botBlind = _bot.GetComponent<MechBlind>();
            _botHealth = _bot.GetComponent<Damageable>();
            _brain = _bot.GetComponent<MechBotBrain>();
            _hud = GameObject.Find("HUD").GetComponent<MechHud>();
            Assert.IsNotNull(_items, "The player's mech carries no special items");
            Assert.IsNotNull(_botBlind, "The bot's mech cannot be blinded");

            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;

            // The bot stands where it is and only watches, so the tests are about the items. Its sights stay
            // pointed the way it faces, which is where the tests put the player.
            _brain.enabled = false;
            yield return Until(() => _controller.IsGrounded, 3f, "The player's mech never landed");
        }

        [TearDown]
        public void TearDown()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        /// <summary>Puts the player in front of the bot and waits until each has the other in its sights.</summary>
        IEnumerator FaceOff(float distance)
        {
            _controller.Teleport(_bot.transform.position + new Vector3(0f, 0f, -distance), Quaternion.identity);
            yield return Until(() => _botTargeting.Candidate == _health, 8f, "The bot never picked up the player");
            _input.AutoLockHeld = true;
            yield return Until(() => _targeting.Current == _botHealth, 4f, "The player never locked the bot");
            _input.AutoLockHeld = false;
        }

        /// <summary>Presses the item key and waits for the mech to act on it.</summary>
        IEnumerator PressItem()
        {
            _input.QueueItem();
            yield return null;
            yield return null;
        }

        /// <summary>Hands the mech an item, the way the lobby's choice does.</summary>
        ItemSlot Carry(string id)
        {
            Assert.IsTrue(_items.Equip(id), $"The mech has no item {id}");
            return _items.Item;
        }

        [Test]
        public void EveryItemHasItsOwnCarryLimitAndCooldown()
        {
            Assert.AreEqual(3, _items.arsenal.Length);
            ItemSlot stealth = _items.Find(Stealth), flashbang = _items.Find(Flashbang), regenerator = _items.Find(Regenerator);
            Assert.AreEqual(ItemKind.Stealth, stealth.kind);
            Assert.AreEqual(ItemKind.Flashbang, flashbang.kind);
            Assert.AreEqual(ItemKind.Regenerator, regenerator.kind);
            Assert.AreEqual(2, stealth.carryLimit);
            Assert.AreEqual(15f, stealth.cooldown);
            Assert.AreEqual(3, flashbang.carryLimit);
            Assert.AreEqual(6f, flashbang.cooldown);
            Assert.AreEqual(2, regenerator.carryLimit);
            Assert.AreEqual(20f, regenerator.cooldown);
            Assert.AreEqual(0.5f, regenerator.repairFraction);
        }

        [UnityTest]
        public IEnumerator OnlyOneItemIsCarried_AndTheHudShowsWhichOne()
        {
            Assert.AreSame(_items.Find(Stealth), _items.Item, "Without a lobby choice the mech carries stealth");
            Assert.AreEqual(2, _items.Item.Count);
            yield return null;
            Assert.AreEqual("STEALTH", _hud.itemName.text);
            Assert.AreEqual("x2", _hud.itemCount.text);

            ItemSlot flashbang = Carry(Flashbang);
            Assert.AreSame(flashbang, _items.Item);
            Assert.AreEqual(flashbang.carryLimit, flashbang.Count, "A newly carried item is fully stocked");
            yield return null;
            Assert.AreEqual("FLASHBANG", _hud.itemName.text);
            Assert.AreEqual("x3", _hud.itemCount.text);
            Assert.AreEqual(flashbang.color, _hud.itemColour.color);

            // The one key uses whatever is carried, and nothing else.
            yield return PressItem();
            Assert.AreEqual(flashbang.carryLimit - 1, flashbang.Count);
            Assert.IsFalse(_items.IsStealthed, "The stealth was left behind");
            Assert.IsFalse(_items.Equip("item.unknown"));
            Assert.AreSame(flashbang, _items.Item);
        }

        [UnityTest]
        public IEnumerator Regenerator_GivesBackHalfOfTheFullArmourAndIsNotWastedOnAWholeMech()
        {
            ItemSlot regenerator = Carry(Regenerator);
            float full = _health.maxHealth;

            yield return PressItem();
            Assert.AreEqual(regenerator.carryLimit, regenerator.Count, "Nothing to repair, so nothing is used up");
            Assert.IsTrue(regenerator.IsReady);

            _health.ApplyDamage(new DamageInfo { amount = full * 0.8f, direction = Vector3.forward, source = _bot });
            Assert.That(_health.Health, Is.EqualTo(full * 0.2f).Within(0.01f));
            yield return PressItem();
            Assert.That(_health.Health, Is.EqualTo(full * 0.7f).Within(0.01f), "It should give back half of the full armour");
            Assert.AreEqual(regenerator.carryLimit - 1, regenerator.Count);
            yield return null;
            Assert.AreEqual($"{Mathf.CeilToInt(full * 0.7f)}", _hud.healthText.text);
            Assert.AreEqual("x1", _hud.itemCount.text);

            // Cooling down: the key does nothing.
            yield return PressItem();
            Assert.That(_health.Health, Is.EqualTo(full * 0.7f).Within(0.01f));
            Assert.AreEqual(regenerator.carryLimit - 1, regenerator.Count);

            // The second one tops the armour up to full and no further.
            regenerator.cooldown = 0f;
            _items.Restock();
            yield return PressItem();
            Assert.AreEqual(full, _health.Health);
        }

        [UnityTest]
        public IEnumerator Stealth_HidesTheMechFromEveryLockUntilItRunsOutAndThenCoolsDown()
        {
            ItemSlot stealth = Carry(Stealth);
            stealth.duration = 1.2f;
            yield return FaceOff(16f);

            var body = _items.camouflaged[0].GetComponentInChildren<Renderer>();
            Assert.IsNotNull(body, "The mech has nothing to camouflage");
            Material worn = body.sharedMaterial;
            Assert.AreNotSame(_items.camouflageMaterial, worn);
            Assert.AreEqual("x2", _hud.itemCount.text);

            yield return PressItem();
            float usedAt = Time.time;
            Assert.IsTrue(_items.IsStealthed, "The stealth key should hide the mech");
            Assert.IsFalse(_health.CanBeTargeted, "A hidden mech cannot be locked on to");
            Assert.AreSame(_items.camouflageMaterial, body.sharedMaterial, "The mech should wear its camouflage");
            Assert.AreEqual(1, stealth.Count, "Using the item should take one from the stock");
            yield return null;
            yield return null;
            Assert.IsNull(_botTargeting.Candidate, "The bot should lose track of a hidden mech");
            Assert.AreEqual("x1", _hud.itemCount.text);
            Assert.AreEqual(_hud.selectedSlotColor, _hud.itemBox.color, "The box lights up while hidden");

            // Camouflage hides the mech from locks, not from whatever happens to hit it.
            float before = _health.Health;
            Assert.IsTrue(_health.ApplyDamage(new DamageInfo { amount = 5f, direction = Vector3.forward, source = _bot }));
            Assert.AreEqual(before - 5f, _health.Health);

            yield return Until(() => !_items.IsStealthed, 2f, "The stealth never ran out");
            Assert.That(Time.time - usedAt, Is.EqualTo(stealth.duration).Within(0.1f));
            Assert.IsTrue(_health.CanBeTargeted);
            Assert.AreSame(worn, body.sharedMaterial, "The mech should be back in its own colours");
            yield return Until(() => _botTargeting.Candidate == _health, 3f, "The bot should pick the mech up again");

            // Still cooling down: the key does nothing and nothing is taken from the stock.
            yield return null;
            Assert.That(_hud.itemCooldown.anchorMax.x, Is.InRange(0.8f, 0.95f), "The box should show the cooldown");
            Assert.AreEqual(_hud.slotColor, _hud.itemBox.color);
            Assert.IsFalse(stealth.IsReady);
            Assert.That(stealth.CooldownLeft, Is.EqualTo(stealth.cooldown - (Time.time - usedAt)).Within(0.05f));
            yield return PressItem();
            Assert.IsFalse(_items.IsStealthed, "An item cannot be used again before its cooldown is over");
            Assert.AreEqual(1, stealth.Count);
        }

        [UnityTest]
        public IEnumerator Stealth_IsGivenAwayByAttacking()
        {
            yield return PressItem();
            Assert.IsTrue(_items.IsStealthed);
            _input.FireHeld = true;
            yield return Until(() => !_items.IsStealthed, 1f, "Firing should give a hidden mech away");
            _input.FireHeld = false;
            Assert.IsTrue(_health.CanBeTargeted);
        }

        [UnityTest]
        public IEnumerator Flashbang_BlindsTheEnemyNearTheFlashAndNotTheMechThatThrewIt()
        {
            ItemSlot flashbang = Carry(Flashbang);
            yield return FaceOff(14f);

            int blinded = -1;
            Vector3 flashAt = Vector3.zero;
            void OnDetonated(FlashGrenade grenade, int count)
            {
                blinded = count;
                flashAt = grenade.transform.position;
            }

            FlashGrenade.Detonated += OnDetonated;
            try
            {
                yield return PressItem();
                Assert.AreEqual(flashbang.carryLimit - 1, flashbang.Count);
                Assert.IsNotNull(UnityEngine.Object.FindAnyObjectByType<FlashGrenade>(), "A grenade should be in the air");
                yield return Until(() => blinded >= 0, flashbang.fuse + 0.5f, "The flashbang never went off");
            }
            finally
            {
                FlashGrenade.Detonated -= OnDetonated;
            }

            Assert.AreEqual(1, blinded, "Only the bot should have been caught in the flash");
            Assert.That(Vector3.Distance(flashAt, _botHealth.AimPoint), Is.LessThan(3f),
                "A flashbang thrown at a locked target should go off at it");
            Assert.IsTrue(_botBlind.IsBlinded);
            Assert.IsFalse(_blind.IsBlinded, "The thrower must not blind itself");
            Assert.AreEqual(_botHealth.maxHealth, _botHealth.Health, "A flashbang does no damage");
            yield return null;
            yield return null;
            Assert.IsNull(_botTargeting.Candidate, "A blinded mech cannot track anything");
            Assert.IsFalse(_hud.flashOverlay.enabled, "The player's own screen stays clear");

            float flashedAt = Time.time;
            yield return Until(() => !_botBlind.IsBlinded, flashbang.duration + 0.5f, "The bot never got its sight back");
            Assert.That(Time.time - flashedAt, Is.EqualTo(flashbang.duration).Within(0.15f));
            yield return Until(() => _botTargeting.Candidate == _health, 3f, "The bot should pick the player up again");
        }

        [UnityTest]
        public IEnumerator Flashbang_DoesNotReachAMechOutsideItsRadius()
        {
            ItemSlot flashbang = Carry(Flashbang);
            // The grenade flies its one second and goes off far short of the bot.
            _controller.Teleport(_bot.transform.position + new Vector3(0f, 0f, -50f), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            Assert.IsNull(_targeting.Current);

            int blinded = -1;
            void OnDetonated(FlashGrenade grenade, int count) => blinded = count;
            FlashGrenade.Detonated += OnDetonated;
            try
            {
                yield return PressItem();
                yield return Until(() => blinded >= 0, flashbang.fuse + 0.5f, "The flashbang never went off");
            }
            finally
            {
                FlashGrenade.Detonated -= OnDetonated;
            }

            Assert.AreEqual(0, blinded);
            Assert.IsFalse(_botBlind.IsBlinded);
        }

        [UnityTest]
        public IEnumerator BlindedPlayer_SeesWhiteAndCannotLockUntilTheSightComesBack()
        {
            yield return FaceOff(16f);
            Assert.IsFalse(_hud.flashOverlay.enabled);

            _blind.Blind(1.6f);
            yield return null;
            yield return null;
            Assert.IsNull(_targeting.Candidate, "A blinded mech loses its lock");
            Assert.IsTrue(_hud.flashOverlay.enabled);
            Assert.That(_hud.flashOverlay.color.a, Is.EqualTo(1f).Within(0.01f), "The screen should be white");

            _input.AutoLockHeld = true;
            yield return new WaitForSeconds(_input.autoLockHoldSeconds + 0.1f);
            _input.AutoLockHeld = false;
            Assert.IsNull(_targeting.Candidate, "Holding the auto lock button does nothing while blind");

            yield return Until(() => _hud.flashOverlay.color.a < 0.9f, 1f, "The white never started to clear");
            Assert.IsTrue(_blind.IsBlinded, "The sight comes back gradually");
            yield return Until(() => !_blind.IsBlinded, 1.5f, "The blindness never ended");
            yield return null;
            Assert.IsFalse(_hud.flashOverlay.enabled);
            _input.AutoLockHeld = true;
            yield return Until(() => _targeting.Current == _botHealth, 3f, "The player should be able to lock again");
            _input.AutoLockHeld = false;
        }

        [UnityTest]
        public IEnumerator Items_RunOutAtTheCarryLimitAndAreRestockedWhenTheMechLaunchesAgain()
        {
            ItemSlot flashbang = Carry(Flashbang);
            flashbang.cooldown = 0f;
            for (int used = 1; used <= flashbang.carryLimit; used++)
            {
                yield return PressItem();
                Assert.AreEqual(flashbang.carryLimit - used, flashbang.Count);
            }

            Assert.AreEqual("x0", _hud.itemCount.text);
            Assert.AreEqual(_hud.emptySlotColor, _hud.itemBox.color, "The box dims when nothing is left");
            Assert.IsFalse(flashbang.IsReady);
            int inTheAir = UnityEngine.Object.FindObjectsByType<FlashGrenade>().Length;
            yield return PressItem();
            Assert.AreEqual(0, flashbang.Count, "Nothing is left to use");
            Assert.That(UnityEngine.Object.FindObjectsByType<FlashGrenade>().Length,
                Is.LessThanOrEqualTo(inTheAir), "No grenade should be thrown with none left");

            // Destroyed and launched again: the stock is full and nothing is cooling down.
            var respawn = _player.GetComponent<MechRespawn>();
            _health.ApplyDamage(new DamageInfo { amount = _health.maxHealth, direction = Vector3.forward, source = _bot });
            Assert.IsTrue(respawn.IsDown);
            yield return Until(() => !respawn.IsDown, respawn.respawnDelay + 1f, "The mech never came back");
            Assert.AreSame(flashbang, _items.Item, "The mech comes back with the same item");
            Assert.AreEqual(flashbang.carryLimit, flashbang.Count);
            Assert.IsTrue(flashbang.IsReady, "A fresh launch starts without cooldowns");
            yield return null;
            yield return null;
            Assert.AreEqual($"x{flashbang.carryLimit}", _hud.itemCount.text);
        }

        [UnityTest]
        public IEnumerator ADestroyedMech_IsNotLeftCamouflaged()
        {
            Carry(Stealth);
            yield return PressItem();
            Assert.IsTrue(_items.IsStealthed);
            _health.ApplyDamage(new DamageInfo { amount = _health.maxHealth, direction = Vector3.forward, source = _bot });
            Assert.IsFalse(_items.IsStealthed);
            Assert.IsFalse(_health.cloaked);
        }
    }
}
