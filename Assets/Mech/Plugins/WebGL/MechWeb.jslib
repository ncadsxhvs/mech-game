mergeInto(LibraryManager.library, {
  // A browser may refuse to capture the mouse, for one when the player clicks within a second of pressing
  // Escape. The refusal arrives as a rejected promise, which the Unity loader would report as a crash with an
  // alert box. Swallowing it leaves the cursor free, and the game asks again on the next click.
  MechWeb_GuardPointerLock: function () {
    if (Element.prototype.mechPointerLockGuarded) return;
    Element.prototype.mechPointerLockGuarded = true;

    var original = Element.prototype.requestPointerLock;
    Element.prototype.requestPointerLock = function () {
      var result;
      try {
        result = original.apply(this, arguments);
      } catch (error) {
        return undefined;
      }

      if (result && typeof result.catch === 'function') return result.catch(function () {});
      return result;
    };
  },
});
