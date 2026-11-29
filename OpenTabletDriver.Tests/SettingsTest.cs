using System;
using System.Collections.Generic;
using System.Linq;
using OpenTabletDriver.Desktop.Profiles;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Logging;
using OpenTabletDriver.Plugin.Tablet;
using Xunit;
using Xunit.Abstractions;

namespace OpenTabletDriver.Tests
{
    public sealed class SettingsTest : IDisposable
    {
        private readonly ITestOutputHelper _outputHelper;

        public SettingsTest(ITestOutputHelper testOutputHelper)
        {
            _outputHelper = testOutputHelper;

            Log.Output += OnLogOnOutput;
        }

        private void OnLogOnOutput(object? _, LogMessage message) => _outputHelper.WriteLine(message.ToString());

        private static IEnumerable<WheelSpecifications> getWheels(uint steps, uint count, uint buttonCount = 1) =>
            Enumerable.Repeat(new WheelSpecifications { RelativeWheelSteps = steps, ButtonCount = buttonCount }, (int)count);

        [Fact]
        public void Wheels_Changing_StepSize_Modifies_Their_Thresholds_Correctly()
        {
            const uint baseSteps = 24;
            const uint multiplier = 3;

            var referenceTablet = new TabletSpecifications
            {
                Digitizer = new DigitizerSpecifications(),
                Pen = new PenSpecifications(),
                Wheels = [.. getWheels(baseSteps, 2)], // 2 similar wheels
            };

            var settings = BindingSettings.GetDefaults(referenceTablet);

            // increase ticks to 4 times base, otherwise step size handling might move the thresholds up
            settings.WheelBindings.ForEach(x =>
            {
                x.ClockwiseActivationThreshold *= 4;
                x.CounterClockwiseActivationThreshold *= 4;
            });

            // intentional multiple lazy evaluate
            // ReSharper disable PossibleMultipleEnumeration
            var thresholds = settings.WheelBindings.Select(x => (x.ClockwiseActivationThreshold, x.CounterClockwiseActivationThreshold));

            var defaultThresholds = thresholds.ToArray();

            // more dense wheels
            referenceTablet.Wheels = [.. getWheels(baseSteps * multiplier, 2)];
            settings.MatchSpecifications(referenceTablet);
            var moreStepsThresholds = thresholds.ToArray();

            // less dense wheels
            referenceTablet.Wheels = [.. getWheels(baseSteps / multiplier, 2)];
            settings.MatchSpecifications(referenceTablet);
            var fewerStepsThresholds = thresholds.ToArray();

            foreach (var (defaultThreshold, moreStepsThreshold, fewerStepsThreshold) in
                     defaultThresholds.Zip(moreStepsThresholds, fewerStepsThresholds))
            {
                Assert.Multiple(() =>
                {
                    // ensure that increasing steps inversely reduces the thresholds
                    Assert.InRange(Math.Abs(defaultThreshold.ClockwiseActivationThreshold / multiplier - moreStepsThreshold.ClockwiseActivationThreshold), -0.001, 0.001);
                }, () =>
                {
                    Assert.InRange(Math.Abs(defaultThreshold.CounterClockwiseActivationThreshold / multiplier - moreStepsThreshold.CounterClockwiseActivationThreshold), -0.001, 0.001);
                }, () =>
                {
                    // ensure that reducing step count inversely increases the thresholds
                    Assert.InRange(Math.Abs(defaultThreshold.ClockwiseActivationThreshold * multiplier - fewerStepsThreshold.ClockwiseActivationThreshold), -0.001, 0.001);
                }, () =>
                {
                    Assert.InRange(Math.Abs(defaultThreshold.CounterClockwiseActivationThreshold * multiplier - fewerStepsThreshold.CounterClockwiseActivationThreshold), -0.001, 0.001);
                });
            }
        }

        private static TabletSpecifications DefaultTablet => new()
        {
            Digitizer = new DigitizerSpecifications { Height = 160, Width = 100, MaxX = 16000, MaxY = 10000 },
            Pen = new PenSpecifications { ButtonCount = 2 },
            MouseButtons = new ButtonSpecifications { ButtonCount = 2 },
            AuxiliaryButtons = new ButtonSpecifications { ButtonCount = 8 },
            Wheels = [.. getWheels(24, 2, 2)],
        };

        private static BindingSettings GetDefaultSettings => BindingSettings.GetDefaults(DefaultTablet);

        private static TabletSpecifications TabletWithExtraButtons => new()
        {
            Digitizer = new DigitizerSpecifications { Height = 160, Width = 100, MaxX = 16000, MaxY = 10000 },
            Pen = new PenSpecifications { ButtonCount = 4 },
            MouseButtons = new ButtonSpecifications { ButtonCount = 4 },
            AuxiliaryButtons = new ButtonSpecifications { ButtonCount = 16 },
            Wheels = [.. getWheels(24, 6, 8)],
        };

        private static TabletSpecifications TabletWithFewerButtons => new()
        {
            Digitizer = new DigitizerSpecifications { Height = 160, Width = 100, MaxX = 16000, MaxY = 10000 },
            Pen = new PenSpecifications { ButtonCount = 1 },
            MouseButtons = new ButtonSpecifications { ButtonCount = 1 },
            AuxiliaryButtons = new ButtonSpecifications { ButtonCount = 7 },
            Wheels = [.. getWheels(24, 1)],
        };

        private static TabletSpecifications TabletWithNullSpecsForButtons => new()
        {
            Digitizer = new DigitizerSpecifications { Height = 160, Width = 100, MaxX = 16000, MaxY = 10000 },
            Pen = new PenSpecifications(),
        };

        [Fact]
        public void SelfTest_TabletWithExtraButtons_Has_Extra_Buttons()
        {
            // default < extra
            Assert.Multiple(() =>
            {
                Assert.True((DefaultTablet.MouseButtons?.ButtonCount ?? 0)
                            < (TabletWithExtraButtons.MouseButtons?.ButtonCount ?? 0));
            }, () =>
            {
                Assert.True((DefaultTablet.AuxiliaryButtons?.ButtonCount ?? 0)
                            < (TabletWithExtraButtons.AuxiliaryButtons?.ButtonCount ?? 0));
            }, () =>
            {
                Assert.True(DefaultTablet.Pen.ButtonCount < TabletWithExtraButtons.Pen.ButtonCount);
            }, () =>
            {
                Assert.True((DefaultTablet.Wheels?.Count ?? 0)
                            < (TabletWithExtraButtons.Wheels?.Count ?? 0));
            }, () =>
            {
                Assert.Equal(DefaultTablet.Wheels?.Select(x => x.ButtonCount) ?? [],
                    (TabletWithExtraButtons.Wheels?.Select(x => x.ButtonCount) ?? []).Take(DefaultTablet.Wheels?.Count ?? 0),
                    (left, right) => left < right);
            });
        }

        [Fact]
        public void SelfTest_TabletWithFewerButtons_Has_Fewer_Buttons()
        {
            // default > fewer
            Assert.Multiple(() =>
            {
                Assert.True((DefaultTablet.MouseButtons?.ButtonCount ?? 0)
                            > (TabletWithFewerButtons.MouseButtons?.ButtonCount ?? 0));
            }, () =>
            {
                Assert.True((DefaultTablet.AuxiliaryButtons?.ButtonCount ?? 0)
                            > (TabletWithFewerButtons.AuxiliaryButtons?.ButtonCount ?? 0));
            }, () =>
            {
                Assert.True(DefaultTablet.Pen.ButtonCount > TabletWithFewerButtons.Pen.ButtonCount);
            }, () =>
            {
                Assert.True((DefaultTablet.Wheels?.Count ?? 0)
                            > (TabletWithFewerButtons.Wheels?.Count ?? 0));
            }, () =>
            {
                Assert.Equal((DefaultTablet.Wheels?.Select(x => x.ButtonCount) ?? []).Take(TabletWithFewerButtons.Wheels?.Count ?? 0),
                    TabletWithFewerButtons.Wheels?.Select(x => x.ButtonCount) ?? [],
                    (left, right) => left > right);
            });
        }

        [Fact]
        public void SelfTest_TabletWithNoButtons_Has_No_Buttons()
        {
            Assert.Multiple(() =>
            {
                Assert.Equal(0u, TabletWithNullSpecsForButtons.Pen.ButtonCount);
            }, () =>
            {
                Assert.Equal(0u, TabletWithNullSpecsForButtons.AuxiliaryButtons?.ButtonCount ?? 0);
            }, () =>
            {
                Assert.Equal(0, TabletWithNullSpecsForButtons.Wheels?.Count ?? 0);
            }, () =>
            {
                Assert.Equal(0u, TabletWithNullSpecsForButtons.MouseButtons?.ButtonCount ?? 0);
            });
        }

        private static void Assert_BindingSettings_Matches_TabletSpecifications(BindingSettings bindingSettings,
            TabletSpecifications tabletSpecifications)
        {
            Assert.Multiple(() =>
            {
                Assert.Equal(bindingSettings.PenButtons.Count, (int)tabletSpecifications.Pen.ButtonCount);
            }, () =>
            {
                Assert.Equal(bindingSettings.AuxButtons.Count, (int)(tabletSpecifications.AuxiliaryButtons?.ButtonCount ?? 0));
            }, () =>
            {
                // number of wheels
                Assert.Equal(bindingSettings.WheelBindings.Count, tabletSpecifications.Wheels?.Count ?? 0);
            }, () =>
            {
                // wheel buttons
                Assert.Equivalent(bindingSettings.WheelBindings.Select(x => x.WheelButtons.Count), tabletSpecifications.Wheels?.Select(x => x.ButtonCount) ?? []);
            }, () =>
            {
                Assert.Equal(bindingSettings.MouseButtons.Count, (int)(tabletSpecifications.MouseButtons?.ButtonCount ?? 0));
            });
        }

        private static void testDefaultsAgainstTabletChange(TabletSpecifications referenceTablet)
        {
            var settingsToMangle = GetDefaultSettings;
            settingsToMangle.MatchSpecifications(referenceTablet);

            Assert_BindingSettings_Matches_TabletSpecifications(settingsToMangle, referenceTablet);
        }

        [Fact]
        public void BindingSettings_Initializes_Binding_Slots_Correctly() =>
            Assert_BindingSettings_Matches_TabletSpecifications(GetDefaultSettings, DefaultTablet);

        [Fact]
        public void BindingSettings_Adding_Buttons_Increases_Binding_Slots() =>
            testDefaultsAgainstTabletChange(TabletWithExtraButtons);

        [Fact]
        public void BindingSettings_Reducing_Buttons_Reduces_Binding_Slots() =>
            testDefaultsAgainstTabletChange(TabletWithFewerButtons);

        [Fact]
        public void BindingSettings_Removing_Buttons_Removes_Binding_Slots() =>
            testDefaultsAgainstTabletChange(TabletWithNullSpecsForButtons);

        [Fact]
        public void BindingSettings_Adding_Buttons_From_Blank_Adds_Binding_Slots()
        {
            var defaultButtonSettingsFromNullSpecs = BindingSettings.GetDefaults(TabletWithNullSpecsForButtons);
            defaultButtonSettingsFromNullSpecs.MatchSpecifications(DefaultTablet);

            Assert_BindingSettings_Matches_TabletSpecifications(defaultButtonSettingsFromNullSpecs, DefaultTablet);
        }

        public void Dispose()
        {
            Log.Output -= OnLogOnOutput;
        }
    }
}
