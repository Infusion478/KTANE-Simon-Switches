using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using KModkit;
using Rnd = UnityEngine.Random;

public class SimonSwitches : MonoBehaviour {

   public KMBombInfo Bomb;
   public KMAudio Audio;
   public KMRuleSeedable RuleSeedable;

   public KMSelectable[] buttons;
   public KMSelectable theSwitch; // I can't simply name this "switch" because that's a statement
   public KMSelectable display;
   public Renderer displayColor;
   public TextMesh displayText;
   public Renderer[] buttonColors;
   public Light[] lights;
   public AudioClip[] SimonSounds;

   private Color32[] possibleColors = new Color32[10]
   {
      new Color32(255, 77, 77, 255),   // Red
      new Color32(77, 169, 255, 255),  // Blue
      new Color32(255, 249, 77, 255),  // Yellow
      new Color32(77, 255, 82, 255),   // Green
      new Color32(0, 179, 179, 255),   // Teal
      new Color32(179, 101, 0, 255),   // Orange
      new Color32(143, 0, 179, 255),   // Purple
      new Color32(179, 0, 128, 255),   // Pink
      new Color32(45, 45, 45, 255),    // Dark gray
      new Color32(127, 127, 127, 255)  // Light gray
   };
   private Color32[] flashingColors = new Color32[8]
   {
      new Color32(179, 54, 54, 255),   // Red
      new Color32(54, 118, 179, 255),  // Blue
      new Color32(179, 174, 54, 255),  // Yellow
      new Color32(54, 179, 58, 255),   // Green
      new Color32(0, 125, 125, 255),   // Teal
      new Color32(125, 71, 0, 255),    // Orange
      new Color32(100, 0, 125, 255),   // Purple
      new Color32(125, 0, 90, 255),    // Pink
   };
   private Coroutine switchCoroutine;
   private Coroutine flashCoroutine;
   private Dictionary<Renderer, Coroutine> fadeCoroutines = new Dictionary<Renderer, Coroutine>();
   private int[] directions = new int[64];
   private int switchState;
   private int[] flashes = new int[10];
   private int[][] buttonsToFlash = new int[10][];
   private int[] correctInputs = new int[5];
   private int stage;
   private int substage;
   private int inputsMade;
   private bool switchUsable = true;
   private bool flippingSwitch;
   private bool displayPulsing;
   private bool struck;

   static int ModuleIdCounter = 1;
   int ModuleId;
   private bool ModuleSolved;

   void Awake() {
      ModuleId = ModuleIdCounter++;
      foreach (KMSelectable button in buttons)
         button.OnInteract += delegate () { buttonPress(button); return false; };
      theSwitch.OnInteract += delegate () { switchFlip(); return false; };
      display.OnInteract += delegate () { StartCoroutine(DisplayPulse()); return false; };
   }

   void buttonPress(KMSelectable button) {
      if (flippingSwitch)
         return;
      button.AddInteractionPunch();
      if (ModuleSolved || substage != 2)
         return;
      for (int i = 0; i < 4; i++)
         if (button == buttons[i]) {
            Audio.PlaySoundAtTransform(SimonSounds[i].name, transform);
            if (flashCoroutine != null) {
               StopCoroutine(flashCoroutine);
               flashCoroutine = null;
            }
            Coroutine coroutine;
            if (fadeCoroutines.TryGetValue(buttonColors[i], out coroutine)) {
               StopCoroutine(coroutine);
               fadeCoroutines.Remove(buttonColors[i]);
            }
            bool correct;
            if ((switchState == 1) ^ (displayText.text == "SWITCH"))
               correct = i == (correctInputs[inputsMade] + 2) % 4;
            else
               correct = i == correctInputs[inputsMade];
            if (correct) {
               fadeCoroutines[buttonColors[i]] = StartCoroutine(FadeButton(buttonColors[i]));
               inputsMade++;
               if (inputsMade == stage + 3) {
                  if (stage != 2) {
                     Debug.LogFormat("[Simon Switches #{0}] Pressed {1}, which is correct. Onto stage {2}!", ModuleId, new[] {"up", "right", "down", "left"}[i], stage + 2);
                     if (switchState == 1) {
                        theSwitch.transform.localEulerAngles = new Vector3(-55, 0, 0);
                        switchState = 0;
                     }
                     stage++;
                     substage = 0;
                     inputsMade = 0;
                     switchUsable = true;
                     for (int j = 0; j < 4; j++)
                        buttonColors[j].material.color = possibleColors[(j + 1) % 4];
                     foreach (Coroutine fading in fadeCoroutines.Values) {
                        StopCoroutine(fading);
                     }
                     fadeCoroutines.Clear();
                     if (stage == 1) {
                        for (int j = 0; j < 4; j++)
                           flashes[j] = Rnd.Range(-4, 4);
                        for (int j = 5; j < 9; j++)
                           if (Rnd.Range(0, 2) == 0)
                              flashes[j] = Rnd.Range(4, 8);
                           else
                              flashes[j] = Rnd.Range(-8, -4);
                     } else {
                        for (int j = 0; j < 5; j++)
                           if (Rnd.Range(0, 3) == 0)
                              flashes[j] = (Rnd.Range(0, 4) * 8) + Rnd.Range(0, 4);
                           else
                              flashes[j] = Rnd.Range(-4, 4);
                        for (int j = 5; j < 10; j++)
                           if (Rnd.Range(0, 3) == 0)
                              flashes[j] = 8;
                           else if (Rnd.Range(0, 2) == 0)
                              flashes[j] = Rnd.Range(4, 8);
                           else
                              flashes[j] = Rnd.Range(-8, -4);
                     }
                     string ordinal = new[] {"second", "third"}[stage - 1];
                     string[] colorNames = {"blue", "yellow", "green", "red", "orange", "purple", "pink", "teal"};
                     string[] flashNames = new string[10];
                     int[] actualFlashes = flashes;
                     for (int j = 0; j < 10; j++) {
                        if (stage != 1 || j % 5 != 4) // One button flashing
                           if (flashes[j] > -1 && flashes[j] < 8) {
                              flashNames[j] = colorNames[flashes[j]];
                              actualFlashes[j] = flashes[j];
                              buttonsToFlash[j] = new[] {flashes[j]};
                           }
                           else if (flashes[j] < 0) // Three buttons flashing
                              switch (flashes[j]) {
                                 case -4:
                                    flashNames[j] = "red/yellow/green";
                                    actualFlashes[j] = 0;
                                    buttonsToFlash[j] = new[] {3, 1, 2};
                                    break;
                                 case -3:
                                    flashNames[j] = "red/blue/green";
                                    actualFlashes[j] = 1;
                                    buttonsToFlash[j] = new[] {3, 0, 2};
                                    break;
                                 case -2:
                                    flashNames[j] = "red/blue/yellow";
                                    actualFlashes[j] = 2;
                                    buttonsToFlash[j] = new[] {3, 0, 1};
                                    break;
                                 case -1:
                                    flashNames[j] = "blue/yellow/green";
                                    actualFlashes[j] = 3;
                                    buttonsToFlash[j] = new[] {0, 1, 2};
                                    break;
                                 case -8:
                                    flashNames[j] = "teal/purple/pink";
                                    actualFlashes[j] = 4;
                                    buttonsToFlash[j] = new[] {7, 5, 6};
                                    break;
                                 case -7:
                                    flashNames[j] = "teal/orange/pink";
                                    actualFlashes[j] = 5;
                                    buttonsToFlash[j] = new[] {7, 4, 6};
                                    break;
                                 case -6:
                                    flashNames[j] = "teal/orange/purple";
                                    actualFlashes[j] = 6;
                                    buttonsToFlash[j] = new[] {7, 4, 5};
                                    break;
                                 case -5:
                                    flashNames[j] = "orange/purple/pink";
                                    actualFlashes[j] = 7;
                                    buttonsToFlash[j] = new[] {4, 5, 6};
                                    break;
                              }
                           else { // Three buttons flashing
                              int flash1, flash2;
                              if (j < 5) {
                                 flash1 = Rnd.Range(0, 4);
                                 do flash2 = Rnd.Range(0, 4); while (flash2 == flash1);
                              } else {
                                 flash1 = Rnd.Range(4, 8);
                                 do flash2 = Rnd.Range(4, 8); while (flash2 == flash1);
                              }
                              if (flash1 > flash2 || flash1 - flash2 == 3) {
                                 int temp = flash1;
                                 flash1 = flash2;
                                 flash2 = temp;
                              }
                              flashNames[j] = colorNames[flash1] + "/" + colorNames[flash2];
                              buttonsToFlash[j] = new[] {flash1, flash2};
                              int addend = j < 5 ? 4 : 0;
                              if (Bomb.GetSerialNumberNumbers().Last() % 2 == 1)
                                 actualFlashes[j] = directions[((flash1 + 1) % 4 + (4 - addend)) * 8 + (flash2 / 4) * 4 + (flash2 + 1) % 4] + addend;
                              else
                                 actualFlashes[j] = directions[(flash1 + 1) % 4 + (4 - addend) + ((flash2 / 4) * 4 + (flash2 + 1) % 4) * 8] + addend;
                           }
                     }
                     Debug.LogFormat("[Simon Switches #{0}] The {1} stage's normal flashes are {2}.", ModuleId, ordinal, flashNames.Take(stage + 3).Join(", "));
                     Debug.LogFormat("[Simon Switches #{0}] The {1} stage's flipped flashes are {2}.", ModuleId, ordinal, flashNames.Skip(5).Take(stage + 3).Join(", "));
                     if (Bomb.GetSerialNumberNumbers().Last() % 2 == 0)
                        for (int j = 0; j < (stage + 3); j++)
                           correctInputs[j] = directions[((actualFlashes[j] / 4) * 4 + (actualFlashes[j] + 1) % 4) * 8 + (actualFlashes[j + 5] / 4) * 4 + (actualFlashes[j + 5] + 1) % 4];
                     else
                        for (int j = 0; j < (stage + 3); j++)
                           correctInputs[j] = directions[(actualFlashes[j] / 4) * 4 + (actualFlashes[j] + 1) % 4 + ((actualFlashes[j + 5] / 4) * 4 + (actualFlashes[j + 5] + 1) % 4) * 8];
                     Debug.LogFormat("[Simon Switches #{0}] The {1} stage's correct inputs are {2}.", ModuleId, ordinal, correctInputs.Take(stage + 3).Select(p => new[] {"up", "right", "down", "left"}[p]).Join(", "));
                     flashCoroutine = StartCoroutine(Flashes(false));
                  } else {
                     Debug.LogFormat("[Simon Switches #{0}] Pressed {1}, which is correct. Module solved!", ModuleId, new[] {"up", "right", "down", "left"}[i]);
                     Solve();
                  }
               } else {
                  Debug.LogFormat("[Simon Switches #{0}] Pressed {1}, which is correct.", ModuleId, new[] {"up", "right", "down", "left"}[i]);
                  if (Rnd.Range(0, 2) == 1)
                     displayText.text = "SWITCH";
                  else
                     displayText.text = "";
                  string state;
                  if (Rnd.Range(0, 2) != switchState) {
                     flippingSwitch = true;
                     state = switchState == 0 ? "up" : "down";
                     switchCoroutine = StartCoroutine(ToggleSwitch());
                  } else
                     state = switchState == 0 ? "down" : "up";
                  Debug.LogFormat("[Simon Switches #{0}] The switch is {1}, and the display {2} saying to switch.", ModuleId, state, displayText.text == "" ? "is not" : "is");
               }
            } else {
               if (switchState == 1) {
                  flippingSwitch = true;
                  switchCoroutine = StartCoroutine(ToggleSwitch());
               }
               foreach (Coroutine fading in fadeCoroutines.Values) {
                  StopCoroutine(fading);
               }
               substage = 0;
               inputsMade = 0;
               switchUsable = true;
               Debug.LogFormat("[Simon Switches #{0}] Pressed {1}, which is incorrect. Strike.", ModuleId, new[] {"up", "right", "down", "left"}[i]);
               Strike();
            }
            break;
         }
   }

   void switchFlip() {
      Audio.PlayGameSoundAtTransform(KMSoundOverride.SoundEffect.ButtonPress, theSwitch.transform);
      theSwitch.AddInteractionPunch(.5f);
      if (ModuleSolved || !switchUsable)
         return;
      substage++;
      switchCoroutine = StartCoroutine(ToggleSwitch());
      StopCoroutine(flashCoroutine);
      flashCoroutine = null;
      for (int i = 0; i < 4; i++)
         lights[i].gameObject.SetActive(false);
      displayText.text = "";
      if (substage == 1) {
         for (int i = 0; i < 4; i++)
            buttonColors[i].material.color = possibleColors[(i + 1) % 4 + 4];
         flashCoroutine = StartCoroutine(Flashes(true));
         Debug.LogFormat("[Simon Switches #{0}] Switched to the flipside.", ModuleId);
      } else {
         switchUsable = false;
         for (int i = 0; i < 4; i++)
            buttonColors[i].material.color = possibleColors[9];
         if (Rnd.Range(0, 2) == 1)
            displayText.text = "SWITCH";
         Debug.LogFormat("[Simon Switches #{0}] Switched to input mode. The display {1} saying to switch.", ModuleId, displayText.text == "" ? "is not" : "is");
      }
   }

   void Start() {
      theSwitch.transform.localEulerAngles = new Vector3(-55, 0, 0);
      for (int i = 0; i < 4; i++)
         buttonColors[i].material.color = possibleColors[(i + 1) % 4];
      for (int i = 0; i < 10; i++) {
         flashes[i] = -10;
      }
      for (int i = 0; i < 5; i++)
         correctInputs[i] = -1;
      var rnd = RuleSeedable.GetRNG();
      if (rnd.Seed != 1)
         Debug.LogFormat("[Simon Switches #{0}] This module is being modified with rule seed {1}.", ModuleId, rnd.Seed);
      for (int i = 0; i < 4; i++)
         for (int j = 0; j < 16; j++)
            directions[i * 16 + j] = i;
      rnd.ShuffleFisherYates(directions);
      for (int i = 0; i < 3; i++) {
         flashes[i] = Rnd.Range(0, 4);
         buttonsToFlash[i] = new[] {flashes[i]};
      }
      for (int i = 5; i < 8; i++) {
         flashes[i] = Rnd.Range(4, 8);
         buttonsToFlash[i] = new[] {flashes[i]};
      }
      Debug.LogFormat("[Simon Switches #{0}] The first stage's normal flashes are {1}.", ModuleId, flashes.Take(3).Select(c => new[] {"blue", "yellow", "green", "red"}[c]).Join(", "));
      Debug.LogFormat("[Simon Switches #{0}] The first stage's flipped flashes are {1}.", ModuleId, flashes.Skip(5).Take(3).Select(c => new[] {"orange", "purple", "pink", "teal"}[c - 4]).Join(", "));
      if (Bomb.GetSerialNumberNumbers().Last() % 2 == 0)
         for (int i = 0; i < 3; i++)
            correctInputs[i] = directions[(flashes[i] + 1) % 4 * 8 + (flashes[i + 5] - 3) % 4 + 4];
      else
         for (int i = 0; i < 3; i++)
            correctInputs[i] = directions[(flashes[i] + 1) % 4 + ((flashes[i + 5] - 3) % 4 + 4) * 8];
      Debug.LogFormat("[Simon Switches #{0}] The first stage's correct inputs are {1}.", ModuleId, correctInputs.Take(3).Select(p => new[] {"up", "right", "down", "left"}[p]).Join(", "));
      flashCoroutine = StartCoroutine(Flashes(false));
   }

   void Solve() {
      StartCoroutine(SolveSound());
      ModuleSolved = true;
      GetComponent<KMBombModule>().HandlePass();
      displayText.text = "GG";
      if (switchState == 0) {
         flippingSwitch = true;
         switchCoroutine = StartCoroutine(ToggleSwitch());
      }
   }

   void Strike() {
      GetComponent<KMBombModule>().HandleStrike();
      struck = true;
      for (int i = 0; i < 4; i++)
         buttonColors[i].material.color = possibleColors[(i + 1) % 4];
      flashCoroutine = StartCoroutine(Flashes(false));
   }

   IEnumerator Flashes(bool flipped) {
      int index = 0;
      displayText.text = "";
      while (true) {
         if (index % (stage + 3) == 0) {
            index = 0;
            yield return new WaitForSeconds(1f);
         }
         if (stage != 0 || struck) {
            if (!flipped)
               for (int i = 0; i < buttonsToFlash[index].Length; i++)
                  Audio.PlaySoundAtTransform(SimonSounds[buttonsToFlash[index][i]].name, transform);
            else
               for (int i = 0; i < buttonsToFlash[index + 5].Length; i++)
                  Audio.PlaySoundAtTransform(SimonSounds[buttonsToFlash[index + 5][i] - 4].name, transform);
         }
         if (!flipped) {
            for (int i = 0; i < buttonsToFlash[index].Length; i++) {
               lights[buttonsToFlash[index][i]].gameObject.SetActive(true);
               buttonColors[buttonsToFlash[index][i]].material.color = flashingColors[(buttonsToFlash[index][i] + 1) % 4];
            }
            for (int i = 0; i < buttonsToFlash[index].Length; i++) {
               displayText.text = new[] {"BLUE", "YELLOW", "GREEN", "RED"}[buttonsToFlash[index][i]];
               yield return new WaitForSeconds(.6f / buttonsToFlash[index].Length);
            }
            for (int i = 0; i < buttonsToFlash[index].Length; i++) {
               lights[buttonsToFlash[index][i]].gameObject.SetActive(false);
               buttonColors[buttonsToFlash[index][i]].material.color = possibleColors[(buttonsToFlash[index][i] + 1) % 4];
            }
         } else {
            for (int i = 0; i < buttonsToFlash[index + 5].Length; i++) {
               lights[buttonsToFlash[index + 5][i] % 4].gameObject.SetActive(true);
               buttonColors[buttonsToFlash[index + 5][i] % 4].material.color = flashingColors[(buttonsToFlash[index + 5][i] - 3) % 4 + 4];
            }
            for (int i = 0; i < buttonsToFlash[index + 5].Length; i++) {
               displayText.text = new[] {"ORANGE", "PURPLE", "PINK", "TEAL"}[buttonsToFlash[index + 5][i] - 4];
               yield return new WaitForSeconds(.6f / buttonsToFlash[index + 5].Length);
            }
            for (int i = 0; i < buttonsToFlash[index + 5].Length; i++) {
               lights[buttonsToFlash[index + 5][i] % 4].gameObject.SetActive(false);
               buttonColors[buttonsToFlash[index + 5][i] % 4].material.color = possibleColors[(buttonsToFlash[index + 5][i] - 3) % 4 + 4];
            }
         }
         displayText.text = "";
         yield return new WaitForSeconds(.4f);
         index++;
      }
   }

   IEnumerator ToggleSwitch() { // Modified from Colored Switches
      bool allowed = true;
      if (!flippingSwitch)
         allowed = switchUsable;
      if (switchCoroutine == null && allowed) {
         switchUsable = false;
         switchState += 1;
         switchState %= 2;
         var switchFrom = (switchState) == 0 ? 55 : -55;
         var switchTo = (switchState) == 0 ? -55 : 55;
         var startTime = Time.fixedTime;
         const float duration = .3f;
         do {
            theSwitch.transform.localEulerAngles = new Vector3(Easing.OutSine(Time.fixedTime - startTime, switchFrom, switchTo, duration), 0, 0);
            yield return null;
         } while (Time.fixedTime < startTime + duration);
         theSwitch.transform.localEulerAngles = new Vector3(switchTo, 0, 0);
         switchCoroutine = null;
         if (substage != 2)
            switchUsable = true;
         flippingSwitch = false;
      }
   }

   IEnumerator FadeButton(Renderer button) {
      float duration = 1f;
      float elapsed = 0f;
      while (elapsed < duration) {
         byte value = (byte)Easing.OutQuad(elapsed, 255, 127, duration);
         button.material.color = new Color32(value, value, value, 255);
         yield return null;
         elapsed += Time.deltaTime;
      }
      fadeCoroutines.Remove(button);
   }

   IEnumerator SolveSound() {
      yield return new WaitForSeconds(0.33f);
      Audio.PlaySoundAtTransform("Solve", transform);
   }

   IEnumerator DisplayPulse() {
      if (displayPulsing)
         yield break;
      displayPulsing = true;
      Audio.PlayGameSoundAtTransform(KMSoundOverride.SoundEffect.CapacitorPop, display.transform);
      float duration = 1f;
      float elapsed = 0f;
      while (elapsed < duration) {
         displayColor.material.color = new Color32((byte)Easing.OutCubic(elapsed, 10, 5, duration), (byte)Easing.OutCubic(elapsed, 192, 96, duration), (byte)Easing.OutCubic(elapsed, 102, 51, duration), 255);
         yield return null;
         elapsed += Time.deltaTime;
      }
      displayPulsing = false;
   }

#pragma warning disable 414
   private readonly string TwitchHelpMessage = @"!{0} flip [Flips the switch] | !{0} up [Presses a button. Only one may be pressed at a time. The first letter can also be used (URDL).]";
#pragma warning restore 414

   IEnumerator ProcessTwitchCommand(string Command) {
      Command = Command.Trim().ToLowerInvariant();
      yield return null;
      if (Command == "flip") {
         if (!switchUsable || flippingSwitch) {
            yield return "sendtochaterror The switch cannot be flipped right now.";
            yield break;
         }
         theSwitch.OnInteract();
         yield break;
      }
      if (!Regex.IsMatch(Command, @"^\s*(u|up|r|right|d|down|l|left)\s*$")) {
         yield return "sendtochaterror Invalid command.";
         yield break;
      }
      switch (Command) {
         case "up": case "u": buttons[0].OnInteract(); break;
         case "right": case "r": buttons[1].OnInteract(); break;
         case "down": case "d": buttons[2].OnInteract(); break;
         case "left": case "l": buttons[3].OnInteract(); break;
      }
   }

   IEnumerator TwitchHandleForcedSolve() {
      while (!ModuleSolved) {
         while (substage != 2) {
            theSwitch.OnInteract();
            yield return new WaitForSeconds(.5f);
         }
         for (int i = 0; i < (stage + 3); i++) {
            if ((switchState == 1) ^ (displayText.text == "SWITCH"))
               buttons[(correctInputs[i] + 2) % 4].OnInteract();
            else
               buttons[correctInputs[i]].OnInteract();
            yield return new WaitForSeconds(.5f);
         }
      }
   }
}
