# UILibrary.Wpf.Instruments

Made from the code by `tools/ApiDocs`; do not edit. [All documentation](../README.md)

| Type | About |
|---|---|
| [`ActuatorKind`](#actuatorkind) |  |
| [`AirPoint`](#airpoint) | A state of the air with its name, such as "After the cooler". |
| [`AlarmCount`](#alarmcount) | One alarm in the statistics. |
| [`AlarmEventArgs`](#alarmeventargs) |  |
| [`AlarmEventKind`](#alarmeventkind) |  |
| [`AlarmFigure`](#alarmfigure) | One number with what is wanted, and whether it is good. |
| [`AlarmFlood`](#alarmflood) |  |
| [`AlarmGoals`](#alarmgoals) | What `AlarmStatistics` counts as too much, for one operator. |
| [`AlarmItem`](#alarmitem) | One alarm of a `UiAlarmPanel`. |
| [`AlarmLog`](#alarmlog) | Writes down every occurrence of the alarms it watches, newest first. |
| [`AlarmRecord`](#alarmrecord) | One occurrence of an alarm. |
| [`AlarmRecordEventArgs`](#alarmrecordeventargs) |  |
| [`AlarmSeverity`](#alarmseverity) |  |
| [`AlarmState`](#alarmstate) |  |
| [`AlarmStatistics`](#alarmstatistics) | How well the alarms of a plant serve its operator: how many come, how often too many come at once, and which ones make most of them. |
| [`AlarmsAcknowledgedEventArgs`](#alarmsacknowledgedeventargs) |  |
| [`ApplianceKind`](#appliancekind) | What a plant is used for, as the rules of the United States divide them. |
| [`BarItem`](#baritem) | A named value of a `UiBarChart`. |
| [`CapacityStage`](#capacitystage) | One step of a machine that works in steps: a compressor, a fan or a heater. |
| [`CauseEffectEventArgs`](#causeeffecteventargs) |  |
| [`CauseEffectItem`](#causeeffectitem) | A cause or an effect of a `CauseEffectMatrix`, such as "High pressure switch open" or "Compressor stopped". |
| [`CauseEffectLink`](#causeeffectlink) | Says that a cause leads to an effect. |
| [`CauseEffectMatrix`](#causeeffectmatrix) | Which causes lead to which effects, as planned, as tested, and as it is now. |
| [`ChartLimit`](#chartlimit) | A dashed line across a chart, such as an alarm limit, with its name and number. |
| [`ChartTimeView`](#charttimeview) | The time that several charts show together, such as trends above each other. |
| [`ChartUnits`](#chartunits) | The units that a refrigeration or air chart shows. |
| [`ColorScale`](#colorscale) | The colors for values from low to high, in a `UiWaterfall` or a `UiHeatMap`. |
| [`CompressorEnvelope`](#compressorenvelope) | A published operating envelope: which compressors, refrigerants and supply it is for, and its zones. |
| [`ControlCheck`](#controlcheck) | Looks for signs. |
| [`ControlLimits`](#controllimits) | The middle of a steady process, and how much its points move by chance. |
| [`ControlPoint`](#controlpoint) | A point of a `UiControlChart`: a value or the mean of a group, and what it is called, such as its time or its number. |
| [`ControlRules`](#controlrules) | Signs that a process is not steady, after L. |
| [`ControlSignal`](#controlsignal) | A sign in the points: the rule, and the first and the last point that belong to it. |
| [`ControllerMode`](#controllermode) |  |
| [`CyclePoint`](#cyclepoint) | A corner of a `RefrigerationCycle`. |
| [`Defrost`](#defrost) | One defrost, from a `DefrostLog`. |
| [`DefrostEnd`](#defrostend) | What ended the heating of a defrost. |
| [`DefrostLog`](#defrostlog) | Cuts the readings of a cooler into defrosts, and says what is wrong with them: ended by time, longer than usual, or not needed so often. |
| [`DefrostPhase`](#defrostphase) | What a cooler does. |
| [`DefrostReading`](#defrostreading) | A reading during a defrost. |
| [`EnergyCalendarView`](#energycalendarview) | What a `UiEnergyCalendar` shows. |
| [`EnergyDay`](#energyday) | What was used on one day. |
| [`EnergyFlow`](#energyflow) | From where to where energy goes. |
| [`EnergyLink`](#energylink) | Energy that goes from one place to another, such as from the grid to the compressors. |
| [`EnergyNode`](#energynode) | A place in an `EnergyFlow`. |
| [`EnergyUse`](#energyuse) | Sorts the use of energy, or of water or gas, into hours and days. |
| [`EnvelopeZone`](#envelopezone) | An area of a compressor's operating envelope. |
| [`EventSequence`](#eventsequence) | Events in the order in which they happened, also when they arrive late or from controllers with different clocks. |
| [`HarmonicLimit`](#harmoniclimit) | The highest share of one harmonic, in percent of the reference. |
| [`Harmonics`](#harmonics) | Works out harmonics. |
| [`HeatExchange`](#heatexchange) | What the two sides of a heat exchanger do together. |
| [`HeatFlow`](#heatflow) |  |
| [`HeatPoint`](#heatpoint) | A place in a heat exchanger. |
| [`HeatSource`](#heatsource) | Something in a panel that gets warm. |
| [`HeatStream`](#heatstream) | The temperature of one side of a heat exchanger on its way through, over the share of the heat, from 0 at its own inlet to 1 at its outlet. |
| [`InstrumentFinding`](#instrumentfinding) | Something that an instrument noticed in its values, in words for the user. |
| [`InstrumentRange`](#instrumentrange) | A named part of a gauge's scale, such as "High" from 80 to 100. |
| [`InterlockEventArgs`](#interlockeventargs) |  |
| [`InterlockItem`](#interlockitem) | One condition that a machine needs, such as "High pressure switch". |
| [`Interlocks`](#interlocks) | The conditions that a machine needs before it starts, and while it runs. |
| [`IoChannel`](#iochannel) | One input or output of a controller or module, for a `UiIoModule`. |
| [`IoChannelEventArgs`](#iochanneleventargs) |  |
| [`IoChannelGroup`](#iochannelgroup) | The channels of one kind. |
| [`IoForceEventArgs`](#ioforceeventargs) |  |
| [`IoKind`](#iokind) |  |
| [`LeakRate`](#leakrate) | The leak rate that one addition of refrigerant stands for. |
| [`LeakRateMethod`](#leakratemethod) | How a leak rate is worked out. |
| [`LeakRules`](#leakrules) | The limits that a `RefrigerantLog` is compared with. |
| [`LeakTask`](#leaktask) | Something that has to be done. |
| [`LedShape`](#ledshape) |  |
| [`LoadCurve`](#loadcurve) | The current of a load from the moment it is switched on, such as a motor that starts. |
| [`LoadStep`](#loadstep) | A current that lasts until a time after the start, in seconds. |
| [`LogicChannel`](#logicchannel) | One on/off signal of a `LogicRecording`. |
| [`LogicRecording`](#logicrecording) | On/off signals that were recorded with one clock, for a `UiLogicAnalyzer`. |
| [`LoopPoint`](#looppoint) | One step of a `LoopTest`: what is put in, what should come out, and what came out. |
| [`LoopRecords`](#looprecords) | Loop tests on paper, in Word and in Excel. |
| [`LoopResponse`](#loopresponse) | What a loop would do, worked out from its model: the setpoint takes a step, and halfway the load does. |
| [`LoopTest`](#looptest) | The test of one input or output from the terminal to the screen: known signals go in at a few points, and what is read is compared. |
| [`LoopTestEventArgs`](#looptesteventargs) |  |
| [`LoopTuning`](#looptuning) | Works out settings for a controller. |
| [`MachineSize`](#machinesize) | The size of a machine, as ISO 20816-3 divides them. |
| [`MoistAir`](#moistair) | Air with water vapor in it, from -60 to 90 °C. |
| [`MotorMode`](#motormode) |  |
| [`MotorStart`](#motorstart) | The current of a motor from the moment it was switched on. |
| [`MotorStartLog`](#motorstartlog) | Finds the starts of a motor in the readings of its current, and says when they change: longer or higher than usual, too close to the trip curve, or without success. |
| [`MotorStartResult`](#motorstartresult) | How a start of a motor went. |
| [`MotorState`](#motorstate) |  |
| [`MotorThermalModel`](#motorthermalmodel) | How warm a motor is, worked out from its current, as a thermal overload relay does it: at 100 % the relay trips. |
| [`PanelBox`](#panelbox) | The outside of a panel, in millimeters, and how well it gives off heat. |
| [`PanelHeat`](#panelheat) | An estimate of how warm it gets in a closed panel, and what helps. |
| [`ParetoAnalysis`](#paretoanalysis) | Sorts things by their size and says how much the largest make together. |
| [`ParetoColumn`](#paretocolumn) |  |
| [`ParetoItem`](#paretoitem) | One thing that is compared in a `UiParetoChart`, such as a reason and how often it came. |
| [`PhaseOrder`](#phaseorder) | Which phase comes after the first one. |
| [`Phasor`](#phasor) | A voltage or a current as an arrow: its size, and its angle in degrees, counterclockwise from the right. |
| [`PidSettings`](#pidsettings) | The settings of a PI or PID controller in the standard form: output = gain × (off + the sum of off over the integral time + the derivative time × the speed of the measured value). |
| [`PositionState`](#positionstate) | How far the position is from the command. |
| [`PowerDemand`](#powerdemand) | The mean power of each quarter of an hour, or of another period, as suppliers bill it. |
| [`PowerLimits`](#powerlimits) | What a `PowerReadings` is compared with. |
| [`PowerPhase`](#powerphase) | What a power meter measures on one phase. |
| [`PowerReadings`](#powerreadings) | The readings of a power meter in a supply with a neutral conductor, for one phase or more. |
| [`PressureReference`](#pressurereference) | What the numbers of a pressure count from. |
| [`ProcessCapability`](#processcapability) | How well a process keeps within what is wanted. |
| [`ProcessModel`](#processmodel) | How a process answers: after the dead time it goes to its new value, fast at first and then slower. |
| [`ProgramRun`](#programrun) | Goes through a `SetpointProgram` with the clock of this computer. |
| [`ProgramSegment`](#programsegment) | One step of a `SetpointProgram`. |
| [`ProgramState`](#programstate) | What a `ProgramRun` does. |
| [`PumpCurve`](#pumpcurve) | The curves of a pump: a smooth line through the points of its data sheet. |
| [`PumpDetail`](#pumpdetail) | What the small chart below the head of a `UiPumpCurve` shows. |
| [`PumpPoint`](#pumppoint) | One point from the data sheet of a pump. |
| [`PushButtonAction`](#pushbuttonaction) |  |
| [`RecordDay`](#recordday) | One day of a `TemperatureRecord`. |
| [`RecordSignature`](#recordsignature) | Who has looked at a day, and what they wrote. |
| [`RecordState`](#recordstate) | How a day of a `TemperatureRecord` went. |
| [`RecorderPaper`](#recorderpaper) |  |
| [`Refrigerant`](#refrigerant) | The properties of a refrigerant, from tables. |
| [`RefrigerantEntry`](#refrigerantentry) | A line of a `RefrigerantLog`. |
| [`RefrigerantLog`](#refrigerantlog) | The book of a refrigeration circuit: what was put in and taken out, the leak rates that follow from it, and what has to be done by when. |
| [`RefrigerantWork`](#refrigerantwork) | What was done to a refrigeration circuit. |
| [`RefrigerationCycle`](#refrigerationcycle) | A simple refrigeration cycle with one compressor stage, from what a controller measures: evaporator, compressor, condenser or gas cooler, valve. |
| [`RequestState`](#requeststate) | What the machine says about a request. |
| [`ScheduleDay`](#scheduleday) | What is wanted on one day. |
| [`ScheduleException`](#scheduleexception) | One or more dates on which its own periods count instead of those of the week, such as a holiday. |
| [`SchedulePeriod`](#scheduleperiod) | A time of a day in which something is on, or has another value than usual. |
| [`ScopeChannel`](#scopechannel) | One input of a `UiScope`. |
| [`ScopeState`](#scopestate) |  |
| [`SequenceEvent`](#sequenceevent) | Something that happened at a time. |
| [`SequenceRow`](#sequencerow) | One line of a `UiEventSequence`. |
| [`SequenceSource`](#sequencesource) | Where events come from, such as a controller with a clock of its own. |
| [`SetpointProgram`](#setpointprogram) | What a setpoint does over time, such as to cool down, hold and defrost. |
| [`SignalReading`](#signalreading) |  |
| [`SignalScale`](#signalscale) | What an electrical signal means, such as 4 to 20 mA for 0 to 10 bar, or the resistance of a Pt100 for a temperature. |
| [`SignalState`](#signalstate) |  |
| [`SparklineKind`](#sparklinekind) |  |
| [`SpectrumBand`](#spectrumband) | What a receiver screen shares: the range in view, the tuned frequency, the filter and the sweeps. |
| [`SpectrumMarker`](#spectrummarker) | A named frequency on a spectrum, such as a station. |
| [`SpectrumSweep`](#spectrumsweep) | The levels of one measurement over a range of frequencies. |
| [`StateTrack`](#statetrack) | The states of one motor or valve over time, for a `UiStateTimeline`. |
| [`StepRecorder`](#steprecorder) | Collects the samples of a step test while it runs. |
| [`StepTest`](#steptest) | A test in which the controller is in manual, everything stands still, and the output takes one step. |
| [`SystemCurve`](#systemcurve) | What the pipes ask for: a head that is always there, and a part that grows with the square of the flow. |
| [`TemperatureDeviation`](#temperaturedeviation) | A time outside the limits that was longer than allowed. |
| [`TemperatureRecord`](#temperaturerecord) | The temperatures of a room, a cabinet or a truck, day by day, as food safety plans such as HACCP ask for: the lowest, the highest and the mean, how long it was outside the limits, and who looked at it. |
| [`TestResult`](#testresult) |  |
| [`Thermocouple`](#thermocouple) | Voltage and temperature of thermocouples. |
| [`ThermocoupleType`](#thermocoupletype) |  |
| [`ThreePhase`](#threephase) | What three phasors of a three-phase supply say together. |
| [`TimelineState`](#timelinestate) | How a `UiStateTimeline` shows a state. |
| [`TreemapItem`](#treemapitem) | A part of a `UiTreemap`. |
| [`TrendPoint`](#trendpoint) | A reading. |
| [`TrendSeries`](#trendseries) | A named line of a `UiTrendChart`. |
| [`TriggerMode`](#triggermode) |  |
| [`TriggerSlope`](#triggerslope) |  |
| [`TripCurve`](#tripcurve) | When a breaker, fuse or relay trips: points of current in amperes and time in seconds, from its data sheet. |
| [`TuningEventArgs`](#tuningeventargs) |  |
| [`TuningProposal`](#tuningproposal) | Settings from one rule, or those the controller has now, with what the loop would do with them. |
| [`TuningRule`](#tuningrule) | The published ways to get settings from a `ProcessModel`. |
| [`TuningSample`](#tuningsample) | One moment of a step test. |
| [`UiAlarmHistory`](#uialarmhistory) | Table of alarm records: when each was raised, acknowledged and cleared. |
| [`UiAlarmPanel`](#uialarmpanel) | Alarm tiles in fixed places. |
| [`UiAlarmStatistics`](#uialarmstatistics) | How well the alarms serve the operator: the numbers of `AlarmStatistics` with their goals, and how many alarms came in each 10 minutes, with the floods marked. |
| [`UiBarChart`](#uibarchart) | Compares one measure across items, as columns from zero. |
| [`UiBulletGraph`](#uibulletgraph) | A bar for the value on shaded ranges, such as poor, fair and good, with a line across at the target. |
| [`UiBusStatus`](#uibusstatus) | The devices on a line, with how fast each answers and how often it does not. |
| [`UiCapacityStages`](#uicapacitystages) | The stages of a compressor pack, a fan wall or a heater: which ones run, how much they give together, and how much is asked for. |
| [`UiCauseEffect`](#uicauseeffect) | The table of causes and effects of a plant: causes in rows, effects in columns, and a letter where one leads to the other. |
| [`UiChart`](#uichart) | Base of the charts: one value axis, limits, and a tooltip that follows the mouse or the arrow keys. |
| [`UiChartRecorder`](#uichartrecorder) | Paper chart recorder with up to four pens that share one scale. |
| [`UiCompressorEnvelope`](#uicompressorenvelope) | Compressor operating envelope: condensing over evaporating temperature, with up to 15 zones that each have their own limitations, and the operating point. |
| [`UiControlChart`](#uicontrolchart) | Tells whether a process is steady: its values one after another, with the limits that chance alone hardly ever goes over. |
| [`UiDefrostView`](#uidefrostview) | One defrost of a `DefrostLog` over time, with the ones before it as faint lines, and how long each of the last ones took. |
| [`UiEnergyCalendar`](#uienergycalendar) | The energy use of a year as colors. |
| [`UiEnergyFlow`](#uienergyflow) | Where energy comes from and where it goes, as bands that are as wide as the energy is much (a Sankey diagram). |
| [`UiEventSequence`](#uieventsequence) | The table of what happened, to the millisecond, such as after a trip: how long after the first trip each event came, and how long after the one before it. |
| [`UiFaceplate`](#uifaceplate) | Front of one control loop: measured value with setpoint, output, and Auto or Manual. |
| [`UiFrequencyReadout`](#uifrequencyreadout) | A frequency in Hz as large digits. |
| [`UiGauge`](#uigauge) | Base of the instruments that show one value on a scale. |
| [`UiHarmonicsChart`](#uiharmonicschart) | The harmonics of a current or voltage in percent, against limits that the app sets. |
| [`UiHeatExchangerProfile`](#uiheatexchangerprofile) | The temperatures of both sides of a heat exchanger along its way, over the heat, with the place where they come closest. |
| [`UiHeatMap`](#uiheatmap) | A grid of values as colors, with the numbers in the fields when there is room, such as the temperatures at the shelves of a cold room. |
| [`UiHistogram`](#uihistogram) | How often values come, with the limits that are wanted and how well the process keeps them. |
| [`UiInstrument`](#uiinstrument) | Base of the gauges, indicators and charts. |
| [`UiInterlockList`](#uiinterlocklist) | Shows why a machine does not start: every condition it needs, with those that are missing, and the one that stopped it. |
| [`UiIoModule`](#uiiomodule) | The inputs and outputs of a controller or module, with a lamp or a value for each, its fault, and whether it is forced. |
| [`UiKnob`](#uiknob) | A round knob that is turned by dragging, with the wheel or with the arrow keys, in steps of `RangeBase.SmallChange`. |
| [`UiLed`](#uiled) | Single status lamp with a label. |
| [`UiLedBar`](#uiledbar) | Row of lamps that light up to the value. |
| [`UiLinearGauge`](#uilineargauge) | Bar on a straight scale. |
| [`UiLogicAnalyzer`](#uilogicanalyzer) | Many on/off signals over the same time, to see which one came first and how long each one lasted. |
| [`UiLoopCheck`](#uiloopcheck) | The sheet for the test of one input or output: what to put in at each point, what should be read, what is read, the error, and whether it is good enough. |
| [`UiLoopTuning`](#uilooptuning) | Settings for a PI or PID controller from a step test: the test with the model found from it, the settings that known rules give, and what the loop would do with each. |
| [`UiManifoldGauge`](#uimanifoldgauge) | The two gauges of a refrigeration technician: the pressures of both sides with the temperature that belongs to each, superheat and subcooling. |
| [`UiMotorFaceplate`](#uimotorfaceplate) | Front of one motor, pump or fan: whether it runs, Off, Hand or Auto, its speed, its current against the rated one, and why it tripped. |
| [`UiMotorStart`](#uimotorstart) | A start of a `MotorStartLog`: the current over the time, the starts before it as faint lines, and when the protection trips. |
| [`UiOperatorControl`](#uioperatorcontrol) | Base of the switches and buttons that ask a machine for something, and check that it did it. |
| [`UiPanelHeat`](#uipanelheat) | How warm it gets in a panel: the estimate of a `PanelHeat`, what gives off the heat, and what helps. |
| [`UiParetoChart`](#uiparetochart) | What matters most: columns from the largest to the smallest, and a line that adds them up to 100 %. |
| [`UiPhasorDiagram`](#uiphasordiagram) | Voltages and currents as arrows, such as those of three phases. |
| [`UiPieChart`](#uipiechart) | Parts of a whole, as slices of a pie or a ring, with their names and shares beside it. |
| [`UiPositionIndicator`](#uipositionindicator) | A control valve or damper with the position it is told to take and the one it has, in percent open. |
| [`UiPowerMeter`](#uipowermeter) | The face of a power meter: the power of all phases, a table of the phases, and what is not as it should be. |
| [`UiPressureEnthalpyDiagram`](#uipressureenthalpydiagram) | The pressure-enthalpy diagram of a refrigerant, with a refrigeration cycle on it. |
| [`UiPsychrometricChart`](#uipsychrometricchart) | The psychrometric chart: temperature and water in the air, with the way of the air through coolers, heaters and rooms. |
| [`UiPumpCurve`](#uipumpcurve) | The curve of a pump and of its pipes, and where the pump works now: from a measured flow, or else where the curves meet. |
| [`UiPushButton`](#uipushbutton) | A round push button with a lamp. |
| [`UiRadialGauge`](#uiradialgauge) | Dial over three quarters of a circle, with ranges, ticks and an optional setpoint. |
| [`UiReadout`](#uireadout) | One large number with its unit and state. |
| [`UiRefrigerantLog`](#uirefrigerantlog) | The leak rates of a `RefrigerantLog` against their limit, the work that was done, and what is due. |
| [`UiRegisterViewer`](#uiregisterviewer) | Raw Modbus registers, and what they mean in every type and byte order. |
| [`UiRunCounter`](#uiruncounter) | How long a machine has run and how often it started, with the time left until its next service. |
| [`UiScope`](#uiscope) | Oscilloscope for up to four fast signals: ten divisions wide and eight high, with a trigger and two cursors. |
| [`UiSelectorSwitch`](#uiselectorswitch) | A turning switch with two to five positions, such as Hand, Off and Auto. |
| [`UiSetpointProgram`](#uisetpointprogram) | A `SetpointProgram` as a line over time, with the place where it is now and the measured value. |
| [`UiSetpointScale`](#uisetpointscale) | A straight gauge on which the setpoint and two limits can be dragged. |
| [`UiSignalConverter`](#uisignalconverter) | Converts between an electrical signal and what it means: type the current, voltage or resistance, the value, the percent, or the number of the analog input, and the others follow. |
| [`UiSignalMeter`](#uisignalmeter) | A needle meter for the strength of a received signal in dBm. |
| [`UiSparkline`](#uisparkline) | A small chart without axes, for a table row or beside a number. |
| [`UiSpectrum`](#uispectrum) | Live spectrum of a receiver: the level at each frequency, with an average, held peaks, markers and the filter. |
| [`UiSpectrumBase`](#uispectrumbase) | Base of the spectrum and the waterfall: frequencies from left to right, the filter at the tuned frequency, and tuning with mouse and keys. |
| [`UiStateTimeline`](#uistatetimeline) | When each motor or valve was in which state, as bars over time, one line for each. |
| [`UiStraightGauge`](#uistraightgauge) | Base of the straight instruments: label, value and state around a horizontal or vertical scale. |
| [`UiTankGauge`](#uitankgauge) | Vessel filled to the value, for levels. |
| [`UiTemperatureRecord`](#uitemperaturerecord) | A month of a `TemperatureRecord`: a row for each day with its line over 24 hours, the lowest and highest temperature, the time outside the limits, and who signed it. |
| [`UiThermalLoad`](#uithermalload) | How warm a motor is by a `MotorThermalModel`: the time that was, and where it goes at the current now. |
| [`UiTimeChart`](#uitimechart) | Base of the charts over time. |
| [`UiTreemap`](#uitreemap) | Parts of a whole as rectangles, for more of them than a pie can show, and for parts within parts, such as the cost of the devices in each panel. |
| [`UiTrendChart`](#uitrendchart) | Lines over time, for live or recorded values that share one unit. |
| [`UiTripCurveChart`](#uitripcurvechart) | When breakers and fuses trip, on logarithmic scales of current and time, with the currents of the loads they protect. |
| [`UiVibrationTrend`](#uivibrationtrend) | The values of a `VibrationTrend` over the zones from good to damage, with the repairs, and where the vibration goes. |
| [`UiWaterfall`](#uiwaterfall) | The sweeps of a receiver as lines of color, the newest at the top. |
| [`UiWeekSchedule`](#uiweekschedule) | A week with a row for each day and the times at which something is on, or has a value of its own. |
| [`UiXYChart`](#uixychart) | One value against another, such as the head of a pump over its flow, with the point where it works now. |
| [`VibrationTrend`](#vibrationtrend) | The vibration of a bearing over weeks and months. |
| [`VibrationZones`](#vibrationzones) | Where a vibration is good or bad. |
| [`WeekSchedule`](#weekschedule) | What is wanted at each time of a week, with exceptions for some dates. |
| [`XYSeries`](#xyseries) | A curve or a group of points of a `UiXYChart`, in the order given. |
| [`XYStyle`](#xystyle) |  |
| [`ZoneLimit`](#zonelimit) | One limitation inside a zone, such as "Speed", "30 to 60 Hz". |

## ActuatorKind

`enum ActuatorKind`

| Value | About |
|---|---|
| `Valve` |  |
| `Damper` |  |


## AirPoint

`sealed record AirPoint`

A state of the air with its name, such as "After the cooler".

| Constructor | About |
|---|---|
| `AirPoint(string Name, MoistAir Air)` | A state of the air with its name, such as "After the cooler". |

| Property | Type | About |
|---|---|---|
| `Air` | `MoistAir` |  |
| `Name` | `string` |  |


## AlarmCount

`sealed record AlarmCount`

One alarm in the statistics.

| Constructor | About |
|---|---|
| `AlarmCount(string Name, AlarmSeverity Severity, int Count, double Share, TimeSpan ActiveTime, int ChatterCount, bool IsStale)` | One alarm in the statistics. |

| Property | Type | About |
|---|---|---|
| `ActiveTime` | `TimeSpan` | How long it was active in the period, in all. |
| `ChatterCount` | `int` | How many of its alarms belong to chattering. |
| `Count` | `int` | Times it was raised in the period. |
| `IsStale` | `bool` |  |
| `Name` | `string` |  |
| `Severity` | `AlarmSeverity` |  |
| `Share` | `double` | Of all alarms, from 0 to 1. |


## AlarmEventArgs

`sealed class AlarmEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `AlarmEventArgs(AlarmEventKind kind, DateTime time, string? by = null)` |  |

| Property | Type | About |
|---|---|---|
| `By` | `string?` | Who acknowledged or shelved it, if known. Null for a shelving that ended by its time. |
| `Kind` | `AlarmEventKind` |  |
| `Time` | `DateTime` |  |


## AlarmEventKind

`enum AlarmEventKind`

| Value | About |
|---|---|
| `Raised` |  |
| `Acknowledged` |  |
| `Cleared` |  |
| `Shelved` |  |
| `Unshelved` |  |


## AlarmFigure

`sealed record AlarmFigure`

One number with what is wanted, and whether it is good.

| Constructor | About |
|---|---|
| `AlarmFigure(string Name, string Value, string Goal, Tone Tone)` | One number with what is wanted, and whether it is good. |

| Property | Type | About |
|---|---|---|
| `Goal` | `string` |  |
| `Name` | `string` |  |
| `Tone` | `Tone` |  |
| `Value` | `string` |  |


## AlarmFlood

`sealed record AlarmFlood`

| Constructor | About |
|---|---|
| `AlarmFlood(DateTime From, DateTime To, int Count)` | `Count`: Alarms raised during the flood. |

| Property | Type | About |
|---|---|---|
| `Count` | `int` | Alarms raised during the flood. |
| `From` | `DateTime` |  |
| `To` | `DateTime` |  |


## AlarmGoals

`sealed record AlarmGoals`

What `AlarmStatistics` counts as too much, for one operator. The numbers to begin with are those that descriptions of EEMUA 191, ISA-18.2 and IEC 62682 give, except those for chattering, which are a common choice. Use what your own rules for alarms say.

| Property | Type | About |
|---|---|---|
| `ChatterCount` | `int` | An alarm chatters when it comes this often within `AlarmGoals.ChatterTime`. 3 to begin with. |
| `ChatterTime` | `TimeSpan` | One minute to begin with. |
| `FloodEnd` | `int` | A flood ends before 10 minutes with fewer alarms than this. 5 to begin with. |
| `FloodShare` | `double` | Good while less than this share of the time is flooded. 0.01 to begin with. |
| `FloodStart` | `int` | A flood begins with more than this many alarms in 10 minutes. 10 to begin with. |
| `Good` | `double` | Good up to this many alarms in 10 minutes, as a mean. 1 to begin with. |
| `Most` | `double` | Too much above this many alarms in 10 minutes, as a mean. 2 to begin with. |
| `Stale` | `int` | Good while there are fewer stale alarms than this. 5 to begin with. |
| `StaleAfter` | `TimeSpan` | An alarm that is active for longer than this is stale. One day to begin with. |


## AlarmItem

`sealed class AlarmItem`

One alarm of a `UiAlarmPanel`. The app sets `AlarmItem.IsActive` from its data, or gives it a `AlarmItem.Limit` and sets the `AlarmItem.Value`. Use it on the UI thread.

| Constructor | About |
|---|---|
| `AlarmItem(string name, AlarmSeverity severity = Alarm, TimeProvider? clock = null)` |  |

| Property | Type | About |
|---|---|---|
| `AcknowledgedAt` | `DateTime?` | When and by whom it was acknowledged, since it was last raised. |
| `AcknowledgedBy` | `string?` |  |
| `ClearDelay` | `TimeSpan` | How long the `AlarmItem.Condition` has to be away before the alarm clears. Zero by default. |
| `ClearedAt` | `DateTime?` | When it ended, since it was last raised. |
| `Condition` | `bool` | What the data says now. The alarm follows it after its delay. |
| `Count` | `int` | Times it became active since it was last acknowledged. |
| `Deadband` | `double` | How far the value has to go back over the limit before the alarm clears, so that a value near the limit does not raise it again and again. |
| `Description` | `string` | Everything in words, for screen readers. |
| `Detail` | `string` | When it was raised, how often, and the value now: "10:57:40 PM, 3 times, 27.3 °C". |
| `Format` | `string` | .NET number format of the value and the limit. |
| `IsActive` | `bool` | Whether the alarm is raised. Setting it does so at once, without the delay. |
| `IsLowLimit` | `bool` | The alarm is raised below the limit, and not above it. |
| `IsShelved` | `bool` |  |
| `Limit` | `double?` | The value at which the alarm is raised. Null for an alarm without one. |
| `LimitText` | `string` | "above 25 °C" or "below 2 bar". |
| `Name` | `string` |  |
| `NeedsAcknowledge` | `bool` |  |
| `RaiseDelay` | `TimeSpan` | How long the `AlarmItem.Condition` has to last before the alarm is raised, so that a short peak does not raise it. Zero by default. |
| `RaisedAt` | `DateTime?` | Local time the alarm last became active. |
| `Severity` | `AlarmSeverity` |  |
| `ShelvedBy` | `string?` |  |
| `ShelvedUntil` | `DateTime?` | When the alarm comes back by itself. Null when it is not shelved. |
| `State` | `AlarmState` |  |
| `StateText` | `string` |  |
| `Unit` | `string?` | Of the value and the limit, such as "°C". |
| `Value` | `double` | The measured value. With a `AlarmItem.Limit`, setting it raises and clears the alarm. NaN, for no signal, leaves the alarm as it is. |
| `ValueText` | `string` |  |

| Method | About |
|---|---|
| `bool Acknowledge(string? by = null)` | Marks the alarm as seen. False when there was nothing to acknowledge. Does not touch the cause. |
| `void Shelve(TimeSpan time, string? by = null)` | Puts the alarm aside for some time, such as while someone repairs what causes it. It does not flash or ask for anything then, and says until when. Its history goes on. When it clears meanwhile, that counts as acknowledged by who shelved it. When it is still active at the end, it asks to be acknowledged as before. |
| `bool Unshelve(string? by = null)` | Ends the shelving before its time. False when the alarm was not shelved. |

| Event | About |
|---|---|
| `Occurred` | Raised for each step, for logs. `AlarmItem.PropertyChanged` only says that something changed. |
| `PropertyChanged` |  |


## AlarmLog

`sealed class AlarmLog`

Writes down every occurrence of the alarms it watches, newest first. In memory only: use `AlarmLog.RecordChanged` to store them. Keep one log for as long as the app runs, and use it on the UI thread.

| Constructor | About |
|---|---|
| `AlarmLog(int capacity = 1000, TimeProvider? clock = null)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` | When full, the oldest closed record goes first. |
| `CompleteSince` | `DateTime` | Every alarm raised after this time has a record here. It moves on when the log is full and drops the oldest. Statistics over a longer time would count too few. |
| `Records` | `ReadOnlyObservableCollection<AlarmRecord>` |  |

| Method | About |
|---|---|
| `void Unwatch(AlarmItem alarm)` | Stops recording. Records it has stay as they are. |
| `void Watch(params IEnumerable<AlarmItem> alarms)` | Starts recording. An alarm that is already up is recorded with the time it was raised. |

| Event | About |
|---|---|
| `RecordChanged` | A record was added, acknowledged or cleared. |


## AlarmRecord

`sealed class AlarmRecord`

One occurrence of an alarm. Create one yourself to show stored history.

| Constructor | About |
|---|---|
| `AlarmRecord(string name, AlarmSeverity severity, DateTime raisedAt)` | One occurrence of an alarm. Create one yourself to show stored history. |

| Property | Type | About |
|---|---|---|
| `AcknowledgedAt` | `DateTime?` |  |
| `AcknowledgedBy` | `string?` |  |
| `ClearedAt` | `DateTime?` |  |
| `Duration` | `TimeSpan?` | From raised to cleared. Null while active. |
| `DurationText` | `string` |  |
| `Format` | `string` |  |
| `IsClosed` | `bool` | Cleared and acknowledged: nothing more will happen to it. |
| `Limit` | `double?` | The limit that it went over. |
| `LimitText` | `string` |  |
| `Name` | `string` |  |
| `RaisedAt` | `DateTime` |  |
| `Severity` | `AlarmSeverity` |  |
| `SeverityText` | `string` | The severity in the language of the app. |
| `StateText` | `string` | The words the alarm panel uses, and "Closed". |
| `Unit` | `string?` |  |
| `Value` | `double?` | The measured value when it was raised. Null for an alarm without one. |
| `ValueText` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## AlarmRecordEventArgs

`sealed class AlarmRecordEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `AlarmRecordEventArgs(AlarmRecord record)` |  |

| Property | Type | About |
|---|---|---|
| `Record` | `AlarmRecord` |  |


## AlarmSeverity

`enum AlarmSeverity`

| Value | About |
|---|---|
| `Warning` |  |
| `Alarm` |  |


## AlarmState

`enum AlarmState`

| Value | About |
|---|---|
| `Normal` | Not active, nothing to acknowledge. |
| `New` | Active and not acknowledged. |
| `Acknowledged` | Active and acknowledged. |
| `Cleared` | No longer active, but nobody acknowledged it. Stays until someone does. |
| `Shelved` | Put aside for some time by the operator. It may be active or not, and asks for nothing. |


## AlarmStatistics

`sealed class AlarmStatistics`

How well the alarms of a plant serve its operator: how many come, how often too many come at once, and which ones make most of them. The numbers of the goals are for one operator, so give it the alarms of one place of work. The larger the period, the more they say: 30 days are often asked for.

| Constructor | About |
|---|---|
| `AlarmStatistics(IEnumerable<AlarmRecord> records, DateTime from, DateTime to, AlarmGoals? goals = null)` | `records`: In any order. Also those that were raised before the period, as they may still be active in it. Alarms with the same name are one. |

| Property | Type | About |
|---|---|---|
| `Alarms` | `IReadOnlyList<AlarmCount>` | The most frequent first. An alarm that was raised before the period and was active in it has the count 0. |
| `Average` | `double` | The mean of 10 minutes. NaN for a shorter period. |
| `Busiest` | `int` | The most in any 10 minutes. |
| `ChatteringCount` | `int` | Different alarms that chattered. |
| `Count` | `int` | Alarms raised in the period. |
| `Figures` | `IReadOnlyList<AlarmFigure>` | The numbers in short, with their goals. |
| `FloodShare` | `double` | Of the time, from 0 to 1. |
| `Floods` | `IReadOnlyList<AlarmFlood>` |  |
| `From` | `DateTime` |  |
| `Goals` | `AlarmGoals` |  |
| `MiddleAnswer` | `TimeSpan?` | From an alarm to its acknowledgement: half of them took longer. Null when none was acknowledged. |
| `Pareto` | `IReadOnlyList<ParetoItem>` | For a `UiParetoChart`. |
| `StaleCount` | `int` | Different alarms that were active for too long. |
| `Steps` | `IReadOnlyList<int>` | How many came in each 10 minutes, from `AlarmStatistics.From` on. The last ones can be fewer minutes. |
| `To` | `DateTime` |  |
| `TopTenShare` | `double` | What the ten most frequent alarms make of all, from 0 to 1. |

| Method | About |
|---|---|
| `IReadOnlyList<ReportTable> ToTables()` | The numbers and the alarms, for Excel or `ReportPages.Of`. |

| Constant or field | About |
|---|---|
| `Step` | The time in which alarms are counted together. |


## AlarmsAcknowledgedEventArgs

`sealed class AlarmsAcknowledgedEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `AlarmsAcknowledgedEventArgs(IReadOnlyList<AlarmItem> alarms)` |  |

| Property | Type | About |
|---|---|---|
| `Alarms` | `IReadOnlyList<AlarmItem>` |  |


## ApplianceKind

`enum ApplianceKind`

What a plant is used for, as the rules of the United States divide them.

| Value | About |
|---|---|
| `CommercialRefrigeration` | Shops, cold stores and the like. |
| `IndustrialProcess` |  |
| `ComfortCooling` | Air conditioning, and what is neither of the others. |


## BarItem

`sealed class BarItem`

A named value of a `UiBarChart`. `Double.NaN` means no signal.

| Constructor | About |
|---|---|
| `BarItem(string name, double value = NaN)` | A named value of a `UiBarChart`. `Double.NaN` means no signal. |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `double` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## CapacityStage

`sealed class CapacityStage`

One step of a machine that works in steps: a compressor, a fan or a heater. The app sets it from its data, on the UI thread.

| Constructor | About |
|---|---|
| `CapacityStage(string name, double size)` | `size`: What it gives at full output, such as 30 kW. |

| Property | Type | About |
|---|---|---|
| `Available` | `double` | What it can give: nothing with a fault, or when it is locked and stands still. |
| `Fault` | `string?` | What is wrong with it, such as "Overload". Null or empty when all is well. |
| `HasFault` | `bool` |  |
| `IsLocked` | `bool` | It is well, but may not start now, such as in the pause after a stop, or because somebody switched it off. |
| `IsRunning` | `bool?` | Null, the default, when nobody knows. |
| `Name` | `string` |  |
| `Output` | `double` | While it runs, in percent of its size. 100 by default; a stage with a variable speed has other values. NaN has no signal. |
| `Running` | `double` | What it gives now, in the unit of its size. NaN when that is not known. |
| `Size` | `double` |  |
| `StateText` | `string` |  |
| `Tone` | `Tone` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## CauseEffectEventArgs

`sealed class CauseEffectEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `CauseEffectEventArgs(CauseEffectItem cause, CauseEffectItem effect, CauseEffectLink? link)` | `link`: Null for an empty field. |

| Property | Type | About |
|---|---|---|
| `Cause` | `CauseEffectItem` |  |
| `Effect` | `CauseEffectItem` |  |
| `Link` | `CauseEffectLink?` |  |


## CauseEffectItem

`sealed class CauseEffectItem`

A cause or an effect of a `CauseEffectMatrix`, such as "High pressure switch open" or "Compressor stopped". Use it on the UI thread.

| Constructor | About |
|---|---|
| `CauseEffectItem(string name, string? tag = null)` | `name`: Said as it is when it has happened. `tag`: The device, such as "-B1". |

| Property | Type | About |
|---|---|---|
| `IsActive` | `bool?` | Whether it is so now. Null, the default, when nobody knows, or for a table without live values. |
| `Name` | `string` |  |
| `Tag` | `string?` |  |
| `Title` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## CauseEffectLink

`sealed class CauseEffectLink`

Says that a cause leads to an effect.

| Property | Type | About |
|---|---|---|
| `Action` | `string` | One to three letters for the field, such as "X" or "S" for stop. Explain them next to the table. |
| `Cause` | `CauseEffectItem` |  |
| `Delay` | `TimeSpan` | How long after the cause the effect comes. |
| `Description` | `string` |  |
| `Effect` | `CauseEffectItem` |  |
| `Result` | `TestResult` |  |
| `TestedAt` | `DateTime?` |  |
| `TestedBy` | `string?` |  |

| Method | About |
|---|---|
| `void SetResult(TestResult result, string? by = null, DateTime? at = null)` | Notes what a test showed. `TestResult.Open` forgets it. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## CauseEffectMatrix

`sealed class CauseEffectMatrix`

Which causes lead to which effects, as planned, as tested, and as it is now. One cause is enough for an effect. For "two of three" make the vote a cause of its own.

| Constructor | About |
|---|---|
| `CauseEffectMatrix(TimeProvider? clock)` |  |

| Property | Type | About |
|---|---|---|
| `Causes` | `ObservableCollection<CauseEffectItem>` |  |
| `Effects` | `ObservableCollection<CauseEffectItem>` |  |
| `Grace` | `TimeSpan` | How much later than planned an effect may be seen, as values from a controller arrive in rounds. 2 seconds by default. |
| `Item` | `CauseEffectLink?` |  |
| `Links` | `IReadOnlyCollection<CauseEffectLink>` |  |
| `Missing` | `IReadOnlyList<CauseEffectLink>` | The links that should have worked by now: their cause is active for longer than the delay, but their effect did not come. |
| `Summary` | `string` | One line, such as "12 links, 5 passed, 1 failed". |

| Method | About |
|---|---|
| `CauseEffectItem AddCause(string name, string? tag = null)` |  |
| `CauseEffectItem AddEffect(string name, string? tag = null)` |  |
| `CauseEffectLink Link(CauseEffectItem cause, CauseEffectItem effect, string action = "X", TimeSpan delay = default)` | Links a cause to an effect. A link that was there before is replaced, and its test with it. |
| `ReportTable ToTable(string? name = null)` | The table for Excel or `ReportPages.Of`: a row for each cause and a column for each effect. A passed test is a "+" and a failed one a "-" after the letters. |
| `bool Unlink(CauseEffectItem cause, CauseEffectItem effect)` | False when there was no link. |

| Event | About |
|---|---|
| `Changed` | After any change of the table, its tests or its live values. |


## ChartLimit

`class ChartLimit : Freezable`

A dashed line across a chart, such as an alarm limit, with its name and number.

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `double` | Default: `NaN`. |


## ChartTimeView

`sealed class ChartTimeView`

The time that several charts show together, such as trends above each other. Give the same one to the `UiTimeChart.TimeView` of each: then they zoom and look back together, show the values of the same moment, and their time axes line up.

| Property | Type | About |
|---|---|---|
| `Pointer` | `DateTime?` | The moment that the user points at in one of the charts. |
| `Span` | `TimeSpan` | How long a time to show. Zero, the default, shows everything. |
| `ViewTime` | `DateTime?` | The newest time to show. Null, the default, follows the newest reading of all the charts. |

| Event | About |
|---|---|
| `Changed` | The time or the zoom is another one. |


## ChartUnits

`enum ChartUnits`

The units that a refrigeration or air chart shows. What the app gives it is always in °C, bar, kJ/kg and g/kg.

| Value | About |
|---|---|
| `Metric` |  |
| `UnitedStates` | °F, psia, Btu/lb and grains of water per pound. |


## ColorScale

`enum ColorScale`

The colors for values from low to high, in a `UiWaterfall` or a `UiHeatMap`. Heat, Ocean and Gray get steadily brighter.

| Value | About |
|---|---|
| `Heat` | Black, violet, orange and white. |
| `Ocean` | Black, blue, turquoise and white. |
| `Gray` |  |
| `Rainbow` | Black, blue, green, yellow and red, as on many receivers. It shows steps that are not in the values, and some of them look alike to color-blind people. |
| `Diverging` | Blue, white and red, for values below and above a middle, such as a wanted temperature. |


## CompressorEnvelope

`sealed class CompressorEnvelope`

A published operating envelope: which compressors, refrigerants and supply it is for, and its zones.

| Constructor | About |
|---|---|
| `CompressorEnvelope(IReadOnlyList<string> models, IReadOnlyList<string> refrigerants, string supply, string source, string note, Func<IReadOnlyList<EnvelopeZone>> zones)` | `source`: Document number and page. `zones`: Makes new zones each time. |

| Property | Type | About |
|---|---|---|
| `Models` | `IReadOnlyList<string>` |  |
| `Name` | `string` | For a list to choose from. |
| `Note` | `string` |  |
| `Refrigerants` | `IReadOnlyList<string>` |  |
| `Source` | `string` | Document number and page. |
| `Supply` | `string` | The supply voltages the chart is for. |

| Method | About |
|---|---|
| `IReadOnlyList<EnvelopeZone> CreateZones()` | New zones each time, for `UiCompressorEnvelope.ShowZones`. |


## ControlCheck

`static class ControlCheck`

Looks for signs.

| Method | About |
|---|---|
| `IReadOnlyList<ControlSignal> Find(IReadOnlyList<double> values, ControlLimits limits, ControlRules rules = Usual)` (static) | Each place where a rule is met. A run that goes on is one sign. NaN ends a run. |
| `string TextOf(ControlRules rule)` (static) | The rule in words. |


## ControlLimits

`sealed record ControlLimits`

The middle of a steady process, and how much its points move by chance. The limits are three sigma from the middle. They come from the process itself, and have nothing to do with what the customer wants.

| Constructor | About |
|---|---|
| `ControlLimits(double Center, double Sigma)` | The middle of a steady process, and how much its points move by chance. The limits are three sigma from the middle. They come from the process itself, and have nothing to do with what the customer wants. |

| Property | Type | About |
|---|---|---|
| `Center` | `double` | The mean. |
| `IsValid` | `bool` |  |
| `Lower` | `double` |  |
| `Sigma` | `double` | The standard deviation of the points on the chart. For means of groups it is smaller than that of the single values. |
| `Upper` | `double` |  |

| Method | About |
|---|---|
| `ControlLimits? FromGroups(IEnumerable<IReadOnlyList<double>> groups)` (static) | For a chart of the means of groups of 2 to 10 values that were taken together, from the mean range within the groups. All groups have the same size. |
| `ControlLimits? FromValues(IEnumerable<double> values)` (static) | For a chart of single values, from the mean difference between each value and the next. So a slow drift does not make the limits wide. Null for less than two values. Take at least 20, from a time when all was well. |


## ControlPoint

`record struct ControlPoint`

A point of a `UiControlChart`: a value or the mean of a group, and what it is called, such as its time or its number.

| Constructor | About |
|---|---|
| `ControlPoint(double Value, string Name = "")` | A point of a `UiControlChart`: a value or the mean of a group, and what it is called, such as its time or its number. |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `double` |  |


## ControlRules

`enum ControlRules`

Signs that a process is not steady, after L. S. Nelson, "The Shewhart Control Chart: Tests for Special Causes", Journal of Quality Technology 16, 1984. The more of them are used, the more often one of them comes by chance.

| Value | About |
|---|---|
| `None` |  |
| `Outside` | One point outside the limits. |
| `OneSide` | Nine points in a row on one side of the middle. |
| `Trend` | Six points in a row, each higher than the last, or each lower. |
| `UpAndDown` | Fourteen points in a row that go up and down in turn. |
| `TwoOfThree` | Two of three points in a row more than two sigma from the middle, on the same side. |
| `FourOfFive` | Four of five points in a row more than one sigma from the middle, on the same side. |
| `TooQuiet` | Fifteen points in a row within one sigma. The limits may be too wide. |
| `NoneInside` | Eight points in a row, none of them within one sigma, on either side. |
| `Usual` | The first three. Few false signs, and they find most changes. |
| `All` |  |


## ControlSignal

`record struct ControlSignal`

A sign in the points: the rule, and the first and the last point that belong to it.

| Constructor | About |
|---|---|
| `ControlSignal(ControlRules Rule, int First, int Last)` | A sign in the points: the rule, and the first and the last point that belong to it. |

| Property | Type | About |
|---|---|---|
| `First` | `int` |  |
| `Last` | `int` |  |
| `Rule` | `ControlRules` |  |


## ControllerMode

`enum ControllerMode`

| Value | About |
|---|---|
| `Manual` | The operator sets the output. |
| `Auto` | The controller sets the output, to bring the measured value to the setpoint. |


## CyclePoint

`record struct CyclePoint`

A corner of a `RefrigerationCycle`. The pressure is absolute, in bar.

| Constructor | About |
|---|---|
| `CyclePoint(string Name, double Enthalpy, double Pressure)` | A corner of a `RefrigerationCycle`. The pressure is absolute, in bar. |

| Property | Type | About |
|---|---|---|
| `Enthalpy` | `double` |  |
| `Name` | `string` |  |
| `Pressure` | `double` |  |


## Defrost

`sealed class Defrost`

One defrost, from a `DefrostLog`.

| Property | Type | About |
|---|---|---|
| `CoilHighest` | `double` | The highest temperature of the cooler while it was heated. |
| `End` | `DefrostEnd` |  |
| `Finish` | `DateTime?` | When it was cooling again. Null while it goes on. |
| `HeatingTime` | `TimeSpan` |  |
| `IsPartial` | `bool` | The log did not see how it started, so its times are too short. |
| `Readings` | `IReadOnlyList<DefrostReading>` | With some from before the start, and from the time after it. |
| `RoomBackAfter` | `TimeSpan?` | How long it took after the start until the room was as cold as before, within half a kelvin. Null when it was not, or is not known. |
| `RoomBefore` | `double` | The room just before. |
| `RoomHighest` | `double` |  |
| `Start` | `DateTime` |  |


## DefrostEnd

`enum DefrostEnd`

What ended the heating of a defrost.

| Value | About |
|---|---|
| `Unknown` | It is still heating, or was seen only in part. |
| `Temperature` | The cooler got warm enough. That is how it should be. |
| `Time` | The longest time was over first. |
| `Stopped` | Neither, such as a person. |


## DefrostLog

`sealed class DefrostLog`

Cuts the readings of a cooler into defrosts, and says what is wrong with them: ended by time, longer than usual, or not needed so often. Use it from one thread.

| Constructor | About |
|---|---|
| `DefrostLog(double endTemperature, TimeSpan longestHeating)` | `endTemperature`: The temperature of the cooler that ends the heating, in °C. The setting of the controller. `longestHeating`: The time after which the controller ends the heating anyway. |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` | The oldest defrosts go first. 60 to begin with. |
| `Defrosts` | `IReadOnlyList<Defrost>` |  |
| `EndTemperature` | `double` |  |
| `LongestHeating` | `TimeSpan` |  |
| `RoomMaximum` | `double` | The highest temperature that the room may have, in °C. NaN, the default, for none. |
| `TimeAfter` | `TimeSpan` |  |
| `TimeBefore` | `TimeSpan` | How long to keep readings before and after a defrost. They show whether the room gets cold again. Ten minutes before, and an hour after it. |

| Method | About |
|---|---|
| `void Add(DateTime time, DefrostPhase phase, double coil, double room)` | Adds what the controller says now. Call it all the time, also while the cooler cools. |
| `IReadOnlyList<InstrumentFinding> Check(ChartUnits units = Metric)` | What a person should know about the last defrosts, with the worst first. Empty when all is well. |

| Event | About |
|---|---|
| `Changed` | After each reading. |


## DefrostPhase

`enum DefrostPhase`

What a cooler does. The names are those that most controllers use.

| Value | About |
|---|---|
| `Cooling` |  |
| `PumpDown` | The refrigerant is sucked out of the cooler before it gets warm. |
| `Heating` |  |
| `Dripping` | The water runs off. |
| `FanDelay` | It is cold again, but the fans wait until the last drops have frozen. |


## DefrostReading

`record struct DefrostReading`

A reading during a defrost.

| Constructor | About |
|---|---|
| `DefrostReading(DateTime Time, DefrostPhase Phase, double Coil, double Room)` | A reading during a defrost. |

| Property | Type | About |
|---|---|---|
| `Coil` | `double` | The temperature of the cooler, in °C. NaN when it is not known. |
| `Phase` | `DefrostPhase` |  |
| `Room` | `double` | The temperature of the air in the room, in °C. NaN when it is not known. |
| `Time` | `DateTime` |  |


## EnergyCalendarView

`enum EnergyCalendarView`

What a `UiEnergyCalendar` shows.

| Value | About |
|---|---|
| `Days` | A field for each day, with the weeks side by side. It shows weekends, holidays and seasons. |
| `Hours` | A field for each hour, with the days side by side and midnight at the top. It shows what runs at night, and what starts too early. |


## EnergyDay

`record struct EnergyDay`

What was used on one day.

| Constructor | About |
|---|---|
| `EnergyDay(DateOnly Date, double Energy, TimeSpan Covered, bool IsEstimated)` | What was used on one day. |

| Property | Type | About |
|---|---|---|
| `Covered` | `TimeSpan` | For how much of the day it is known. |
| `Date` | `DateOnly` |  |
| `Energy` | `double` |  |
| `IsComplete` | `bool` | At least 23 hours are known, which is the shortest day, when summer time starts. |
| `IsEstimated` | `bool` | Part of it comes from a long time without readings that went past midnight, and was spread evenly. |


## EnergyFlow

`sealed class EnergyFlow`

From where to where energy goes. Links between the same two places are added up, and those that are not above zero are left out.

| Constructor | About |
|---|---|
| `EnergyFlow(params IEnumerable<EnergyLink> links)` |  |

| Property | Type | About |
|---|---|---|
| `ColumnCount` | `int` |  |
| `Item` | `EnergyNode?` |  |
| `Links` | `IReadOnlyList<EnergyLink>` |  |
| `Nodes` | `IReadOnlyList<EnergyNode>` | In the order in which the links name them. |
| `Total` | `double` | All that comes from the sources. |


## EnergyLink

`sealed record EnergyLink`

Energy that goes from one place to another, such as from the grid to the compressors.

| Constructor | About |
|---|---|
| `EnergyLink(string From, string To, double Value)` | Energy that goes from one place to another, such as from the grid to the compressors. |

| Property | Type | About |
|---|---|---|
| `From` | `string` |  |
| `To` | `string` |  |
| `Value` | `double` |  |


## EnergyNode

`sealed class EnergyNode`

A place in an `EnergyFlow`.

| Property | Type | About |
|---|---|---|
| `Column` | `int` | From 0 at the left. A place is to the right of all that it gets energy from, and ends are at the right. |
| `Difference` | `double` | What comes in and does not go on, such as a loss that nobody measures. Below zero when more goes out than comes in. 0 for sources and ends. |
| `In` | `double` | All that comes to it. 0 for a source. |
| `Name` | `string` |  |
| `Out` | `double` | All that goes on from it. 0 for an end. |
| `Value` | `double` | The larger one of `EnergyNode.In` and `EnergyNode.Out`. |


## EnergyUse

`sealed class EnergyUse`

Sorts the use of energy, or of water or gas, into hours and days. Feed it the readings of a meter, or amounts that are already worked out. All times are local times. Use it from one thread.

| Property | Type | About |
|---|---|---|
| `Days` | `IReadOnlyCollection<EnergyDay>` |  |
| `Item` | `EnergyDay?` |  |
| `LongestGap` | `TimeSpan` | What was used in a longer time than this is marked as spread evenly when it goes past midnight. Two hours to begin with. |

| Method | About |
|---|---|
| `void Add(DateTime from, DateTime to, double energy)` | An amount that was used between two times. It is spread evenly over them. Below zero is energy that was given back. |
| `void AddReading(DateTime time, double counter)` | The reading of a meter that only counts up. The first one is the start. NaN is left out, so what was used without a signal is counted when the signal is back. A smaller reading than the last is taken as a new meter: it is a new start, and what was used since the last reading is not known. |
| `void Clear()` |  |
| `IReadOnlyList<double> HoursOf(DateOnly day)` | The 24 hours of a day. NaN where nothing is known. The hour that comes twice at the end of summer time holds both. |

| Event | About |
|---|---|
| `Changed` | After each amount. |


## EnvelopeZone

`sealed class EnvelopeZone`

An area of a compressor's operating envelope. To change a zone that is shown, put a new one in its place.

| Property | Type | About |
|---|---|---|
| `Limits` | `Collection<ZoneLimit>` |  |
| `Name` | `string` |  |
| `Number` | `string` | The manufacturer's own number, such as "1.4". Empty, the default, uses the place in the list. |
| `Points` | `PointCollection` | The corners in order: evaporating temperature, condensing temperature. |
| `Tone` | `Tone` | Success for normal operation, Warning for restricted, Danger for short times only or not allowed. |

| Method | About |
|---|---|
| `bool Contains(double evaporating, double condensing)` | True inside and on the edge. |


## EventSequence

`sealed class EventSequence`

Events in the order in which they happened, also when they arrive late or from controllers with different clocks. It says which trip came first, and when that is not certain. Use it on the UI thread.

| Constructor | About |
|---|---|
| `EventSequence(int capacity = 10000)` | `capacity`: When full, the oldest events go first. |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `Events` | `IReadOnlyList<SequenceEvent>` | The oldest first. |
| `FirstTrip` | `SequenceEvent?` | The first trip by its time. Null when there is none. |
| `PossibleFirstTrips` | `IReadOnlyList<SequenceEvent>` | All trips that may have been the first, as the clocks are not exact enough to tell. One when it is certain. |
| `Summary` | `string` | In a sentence, which trip came first. |

| Method | About |
|---|---|
| `void Add(params IEnumerable<SequenceEvent> events)` |  |
| `void Clear()` |  |
| `void Unwatch(AlarmItem alarm)` |  |
| `void Watch(params IEnumerable<AlarmItem> alarms)` | Writes down when these alarms are raised and cleared, with the clock of this computer. That is as exact as the app sees them, and not more. |

| Event | About |
|---|---|
| `Changed` |  |


## HarmonicLimit

`record struct HarmonicLimit`

The highest share of one harmonic, in percent of the reference.

| Constructor | About |
|---|---|
| `HarmonicLimit(int Order, double Percent)` | The highest share of one harmonic, in percent of the reference. |

| Property | Type | About |
|---|---|---|
| `Order` | `int` |  |
| `Percent` | `double` |  |


## Harmonics

`static class Harmonics`

Works out harmonics.

| Method | About |
|---|---|
| `double Distortion(IReadOnlyList<double> amplitudes, double reference = NaN)` (static) | The total distortion in percent: all orders from the second on, over the fundamental or another reference. NaN when that is zero. |
| `double[] FromSamples(IReadOnlyList<double> samples, int periods, int orders = 25)` (static) | The amplitudes of the first orders, from samples at equal distances. They have to be of whole periods, because half a period more shows up as harmonics that are not there. |


## HeatExchange

`sealed class HeatExchange`

What the two sides of a heat exchanger do together.

| Constructor | About |
|---|---|
| `HeatExchange(HeatStream hot, HeatStream cold, HeatFlow flow = Counter)` |  |

| Property | Type | About |
|---|---|---|
| `Cold` | `HeatStream` |  |
| `Flow` | `HeatFlow` |  |
| `HasSignal` | `bool` |  |
| `Hot` | `HeatStream` |  |
| `IsPossible` | `bool` | False when the cold side would be as warm as the hot one somewhere. Then a sensor is wrong, or the flow goes the other way. |
| `MeanDifference` | `double` | The mean temperature difference in kelvin, for a surface that is equally good everywhere. For two straight lines it is the logarithmic mean. With boiling or condensing it is right too, because it is worked out part by part. |
| `Pinch` | `HeatPoint` | Where the two come closest. |
| `Points` | `IReadOnlyList<HeatPoint>` | The corners of both sides, from the inlet of the hot side to its outlet. Between them the lines are straight. |

| Method | About |
|---|---|
| `HeatPoint At(double share)` |  |
| `double Conductance(double heat)` | What the surface is worth in kW/K, for the heat in kW that goes over. When it falls over the months at a like load, the surface may be dirty. |
| `double LogMean(double a, double b)` (static) | The logarithmic mean of two differences above zero. |


## HeatFlow

`enum HeatFlow`

| Value | About |
|---|---|
| `Counter` | The two sides go against each other. The best use of the surface. |
| `Parallel` | Both go in at the same end. |


## HeatPoint

`record struct HeatPoint`

A place in a heat exchanger. The share of the heat counts from the inlet of the hot side.

| Constructor | About |
|---|---|
| `HeatPoint(double Share, double Hot, double Cold)` | A place in a heat exchanger. The share of the heat counts from the inlet of the hot side. |

| Property | Type | About |
|---|---|---|
| `Cold` | `double` |  |
| `Difference` | `double` | In kelvin. Heat only goes over where it is above zero. |
| `Hot` | `double` |  |
| `Share` | `double` |  |


## HeatSource

`sealed record HeatSource`

Something in a panel that gets warm.

| Constructor | About |
|---|---|
| `HeatSource(string Name, double Watts)` | Something in a panel that gets warm. |

| Property | Type | About |
|---|---|---|
| `Count` | `int` |  |
| `Load` | `double` | The share of the watts that counts, in percent: for a device that is not always on, or not at full load. |
| `Name` | `string` | Such as "Drive -U1". |
| `Total` | `double` |  |
| `Watts` | `double` | What one of them gives off at full load. It is in the data sheet, as power loss or heat dissipation. |


## HeatStream

`sealed class HeatStream`

The temperature of one side of a heat exchanger on its way through, over the share of the heat, from 0 at its own inlet to 1 at its outlet. It assumes that the pressure stays the same.

| Constructor | About |
|---|---|
| `HeatStream(string name, IEnumerable<Point> points)` | `points`: X is the share of the heat, from 0 to 1, each one larger than the last. Y is the temperature in °C. |
| `HeatStream(string name, double inlet, double outlet)` | A side that neither boils nor condenses, such as water, brine or dry air. An outlet like the inlet is a steady temperature. |

| Property | Type | About |
|---|---|---|
| `HasSignal` | `bool` |  |
| `Inlet` | `double` |  |
| `Name` | `string` |  |
| `Outlet` | `double` |  |
| `Points` | `IReadOnlyList<Point>` |  |

| Method | About |
|---|---|
| `double At(double share)` | The temperature at a share of the heat. |
| `HeatStream Condensing(string name, RefrigerationCycle cycle)` (static) | The refrigerant in the condenser or gas cooler, from a cycle. |
| `HeatStream Evaporating(string name, RefrigerationCycle cycle)` (static) | The refrigerant in the evaporator, with the suction line, from a cycle. |
| `HeatStream OfRefrigerant(string name, Refrigerant refrigerant, double pressure, double inletEnthalpy, double outletEnthalpy)` (static) | A refrigerant between two enthalpies in kJ/kg, at an absolute pressure in bar. It takes the steady or gliding temperature of boiling and condensing from the tables. |


## InstrumentFinding

`sealed record InstrumentFinding`

Something that an instrument noticed in its values, in words for the user.

| Constructor | About |
|---|---|
| `InstrumentFinding(Tone Tone, string Text)` | Something that an instrument noticed in its values, in words for the user. |

| Property | Type | About |
|---|---|---|
| `Text` | `string` |  |
| `Tone` | `Tone` |  |


## InstrumentRange

`class InstrumentRange : Freezable`

A named part of a gauge's scale, such as "High" from 80 to 100. A value on the border belongs to the upper range.

| Property | Type | About |
|---|---|---|
| `From` | `double` | Leave out for "from the start of the scale". Default: `-Infinity`. |
| `Name` | `string` | Shown with the value, so that color is not the only sign. |
| `To` | `double` | Leave out for "to the end of the scale". Default: `Infinity`. |
| `Tone` | `Tone` | Default: `Neutral`. |


## InterlockEventArgs

`sealed class InterlockEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `InterlockEventArgs(InterlockItem item)` |  |

| Property | Type | About |
|---|---|---|
| `Item` | `InterlockItem` |  |


## InterlockItem

`sealed class InterlockItem`

One condition that a machine needs, such as "High pressure switch". The app sets `InterlockItem.IsMet` from its data. Use it on the UI thread.

| Constructor | About |
|---|---|
| `InterlockItem(string name, string? detail = null)` | `name`: Said as it is when all is well, such as "Oil pressure present". `detail`: Where to look, such as the tag of the switch. |

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Detail` | `string?` |  |
| `IsBypassed` | `bool` | The controller does without this condition now. It is only shown here; the bypass itself is made in the controller. |
| `IsFirst` | `bool` |  |
| `IsMet` | `bool?` | Null, the default, when nobody knows, such as without a connection. |
| `IsOpen` | `bool` | Whether it needs a look: not met, not known, or the one that stopped the machine. |
| `Name` | `string` |  |
| `StateText` | `string` |  |
| `StopText` | `string` |  |
| `StoppedAt` | `DateTime?` | When this condition stopped the machine, if it was the first one that went away. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## Interlocks

`sealed class Interlocks : ObservableCollection<InterlockItem>`

The conditions that a machine needs before it starts, and while it runs. It remembers which one went away first, because others often follow when the machine stops.

| Constructor | About |
|---|---|
| `Interlocks(TimeProvider? clock)` |  |

| Property | Type | About |
|---|---|---|
| `First` | `IReadOnlyList<InterlockItem>` | What stopped the machine the last time: one condition, or more when they went away together. It stays when they come back, until `Interlocks.ClearFirst` or the next stop. |
| `HasFirst` | `bool` |  |
| `IsReady` | `bool?` | True when every condition is met or bypassed, false when one is missing, null when one is not known, or there are none. |
| `Missing` | `int` | How many conditions are missing. Those that are not known do not count. |
| `SameTime` | `TimeSpan` | Conditions that go away within this time of the first one count as first too, because nobody can tell their order. Values that are read in one round come right after each other. 0.1 seconds by default. |
| `Summary` | `string` | One line for the user, such as "2 conditions missing". |

| Method | About |
|---|---|
| `void ClearFirst()` | Forgets what stopped the machine. |
| `void SetFirst(InterlockItem item, DateTime time)` | Says which condition was the first, for a controller that finds it out itself. That is surer than here, because it looks many times a second. |

| Event | About |
|---|---|
| `Stopped` | When all conditions were met and one went away. |


## IoChannel

`sealed class IoChannel`

One input or output of a controller or module, for a `UiIoModule`. The app sets it from its data, on the UI thread.

| Constructor | About |
|---|---|
| `IoChannel(IoKind kind, string terminal, string? name = null)` | `terminal`: As it is written on the module, such as "DI1". `name`: What is wired to it, such as "-S1, door switch". Null for a spare one. |

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Detail` | `string` | The name. A fault stands before it, so that it is read first and never cut off. |
| `Fault` | `string?` | What is wrong with the channel, such as "Broken wire". Null or empty when all is well. |
| `Format` | `string` | .NET number format of an analog value. |
| `HasFault` | `bool` |  |
| `HasSignal` | `bool` |  |
| `IsDigital` | `bool` |  |
| `IsForced` | `bool` | The controller holds the channel at a value, whatever the program or the sensor says. Set it from what the controller reports. |
| `IsOn` | `bool` |  |
| `Kind` | `IoKind` |  |
| `Name` | `string?` |  |
| `Terminal` | `string` |  |
| `Tone` | `Tone` |  |
| `Unit` | `string?` |  |
| `Value` | `double` | For a digital channel 0 is off, and anything else is on. NaN, the default, is no signal. |
| `ValueText` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## IoChannelEventArgs

`sealed class IoChannelEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `IoChannelEventArgs(IoChannel channel)` |  |

| Property | Type | About |
|---|---|---|
| `Channel` | `IoChannel` |  |


## IoChannelGroup

`sealed record IoChannelGroup`

The channels of one kind.

| Constructor | About |
|---|---|
| `IoChannelGroup(IoKind Kind, IReadOnlyList<IoChannel> Channels)` | The channels of one kind. |

| Property | Type | About |
|---|---|---|
| `Channels` | `IReadOnlyList<IoChannel>` |  |
| `Kind` | `IoKind` |  |
| `Title` | `string` |  |


## IoForceEventArgs

`sealed class IoForceEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `IoForceEventArgs(IoChannel channel, double? value)` | `value`: What the operator wants the channel to be held at. Null gives it back to the program. |

| Property | Type | About |
|---|---|---|
| `Channel` | `IoChannel` |  |
| `Value` | `double?` |  |


## IoKind

`enum IoKind`

| Value | About |
|---|---|
| `DigitalInput` |  |
| `DigitalOutput` |  |
| `AnalogInput` |  |
| `AnalogOutput` |  |


## LeakRate

`sealed record LeakRate`

The leak rate that one addition of refrigerant stands for.

| Constructor | About |
|---|---|
| `LeakRate(DateOnly Date, double Amount, int Days, double Percent, bool IsTooHigh)` | The leak rate that one addition of refrigerant stands for. |

| Property | Type | About |
|---|---|---|
| `Amount` | `double` | What was added, in kg. For `LeakRateMethod.RollingAverage` all that counts. |
| `Date` | `DateOnly` |  |
| `Days` | `int` | The days that it is worked out from. |
| `IsTooHigh` | `bool` |  |
| `Percent` | `double` | The part of the charge that is lost in a year. |


## LeakRateMethod

`enum LeakRateMethod`

How a leak rate is worked out. A company uses the same way for all its plants.

| Value | About |
|---|---|
| `Annualized` | What was added, as if it went on like since the last addition for a year. |
| `RollingAverage` | All that was added within a year, or since the last `RefrigerantWork.FollowUpTest`. |


## LeakRules

`sealed record LeakRules`

The limits that a `RefrigerantLog` is compared with. Set your own for other countries.

| Constructor | About |
|---|---|
| `LeakRules(double Limit)` | The limits that a `RefrigerantLog` is compared with. Set your own for other countries. |

| Property | Type | About |
|---|---|---|
| `FollowUpDays` | `int` | The days from the first test to the second. |
| `InspectionMonths` | `int` | The months between two inspections in the year after a repair. |
| `LargeCharge` | `double` | A plant with this charge, in kg, or more is looked at each `LeakRules.LargeInspectionMonths`. |
| `LargeInspectionMonths` | `int` |  |
| `Limit` | `double` | The highest leak rate, in % a year. |
| `RepairDays` | `int` | The days from a leak rate that is too high to a repair with its first test. |
| `ReportFrom` | `double` | A plant that loses this much of its charge in a calendar year, in %, has to be reported. |
| `Since` | `DateOnly?` | From this day on. The first leak rate after it is worked out in a way of its own. |
| `SmallestCharge` | `double` | Plants with less refrigerant than this, in kg, are left alone. |

| Method | About |
|---|---|
| `LeakRules UnitedStates(ApplianceKind kind)` (static) | 40 CFR 84.106 of the United States, as of December 2026. It is for HFCs and other substitutes with a global warming potential above 53, and leaves out small air conditioners and transport refrigeration: whether it is meant for a plant is up to you. |


## LeakTask

`sealed record LeakTask`

Something that has to be done.

| Constructor | About |
|---|---|
| `LeakTask(string Text, DateOnly Due)` | Something that has to be done. |

| Property | Type | About |
|---|---|---|
| `Due` | `DateOnly` |  |
| `Text` | `string` |  |


## LedShape

`enum LedShape`

| Value | About |
|---|---|
| `Round` |  |
| `Square` |  |


## LoadCurve

`sealed class LoadCurve`

The current of a load from the moment it is switched on, such as a motor that starts.

| Constructor | About |
|---|---|
| `LoadCurve(string name, params IEnumerable<LoadStep> steps)` |  |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Steps` | `IReadOnlyList<LoadStep>` |  |

| Method | About |
|---|---|
| `LoadCurve Motor(string name, double ratedCurrent, double startingCurrent, double startSeconds)` (static) | A motor on the mains: its starting current until it runs, then the rated current. Its first peak is not in it: add a step of its own for that. |


## LoadStep

`record struct LoadStep`

A current that lasts until a time after the start, in seconds. The last one of a load may be infinite.

| Constructor | About |
|---|---|
| `LoadStep(double Current, double Until)` | A current that lasts until a time after the start, in seconds. The last one of a load may be infinite. |

| Property | Type | About |
|---|---|---|
| `Current` | `double` |  |
| `Until` | `double` |  |


## LogicChannel

`sealed class LogicChannel`

One on/off signal of a `LogicRecording`.

| Constructor | About |
|---|---|
| `LogicChannel(string name, string? detail = null)` | `detail`: Such as what is wired to it. |

| Property | Type | About |
|---|---|---|
| `Detail` | `string?` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `bool? StateAt(double seconds)` | Whether it was on at a time. Null when that is not known. |


## LogicRecording

`sealed class LogicRecording`

On/off signals that were recorded with one clock, for a `UiLogicAnalyzer`. It keeps only the changes, so that a long quiet time takes no memory. Times are in seconds from any start. Use it on the UI thread.

| Constructor | About |
|---|---|
| `LogicRecording(IEnumerable<LogicChannel> channels, int capacity = 100000)` | `capacity`: How many changes are kept for each channel, at least. |
| `LogicRecording(params string[] names)` |  |

| Property | Type | About |
|---|---|---|
| `Channels` | `IReadOnlyList<LogicChannel>` |  |
| `End` | `double` | Until when all channels are known. |
| `IsEmpty` | `bool` |  |

| Method | About |
|---|---|
| `void Add(LogicChannel channel, double seconds, bool? isOn)` | Notes the state of a channel from a time on. All others are taken to stay as they are until then, so add in order of time. |
| `void AddSamples(double start, double samplesPerSecond, ReadOnlySpan<UInt32> samples)` | Adds samples that were taken at a fixed pace, as from the trace of a controller. The lowest bit of each is the first channel. |
| `void Advance(double seconds)` | Says that nothing changed until a time. |
| `void Clear()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## LoopPoint

`sealed class LoopPoint`

One step of a `LoopTest`: what is put in, what should come out, and what came out.

| Property | Type | About |
|---|---|---|
| `Applied` | `double` | What the tester sets: the signal of an input, or the value of an output. 0 or 1 for a digital one. |
| `AppliedText` | `string` |  |
| `Error` | `double` | In percent of the range of what is read. NaN for a digital one, and while nothing was read. |
| `ErrorText` | `string` |  |
| `Expected` | `double` | What should be read then: the value of an input, or the signal of an output. |
| `ExpectedText` | `string` |  |
| `IsDigital` | `bool` |  |
| `IsNext` | `bool` | The next one to be measured. |
| `Measured` | `double` | What was read, in the unit of `LoopPoint.Expected`. NaN, the default, for not yet. A change takes away who signed the test. |
| `MeasuredChoice` | `int` | For a list of nothing, Off and On: 0, 1 or 2. |
| `MeasuredNumber` | `decimal?` | For a number field: empty while nothing was read. |
| `MeasuredText` | `string` |  |
| `Percent` | `double` | Of the range of the value. |
| `Result` | `TestResult` |  |
| `ResultText` | `string` |  |
| `Tone` | `Tone` |  |
| `Unit` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## LoopRecords

`static class LoopRecords`

Loop tests on paper, in Word and in Excel.

| Method | About |
|---|---|
| `UiReport CreateReport(IEnumerable<LoopTest> tests, string? title = null)` (static) | A record to print and sign: a summary, and each loop with its points. `UiReport.SaveWord` makes a Word document of it. |
| `ReportTable ToTable(IEnumerable<LoopTest> tests, string? name = null)` (static) | A row for each point, for Excel or `ReportPages.Of`. |


## LoopResponse

`sealed class LoopResponse`

What a loop would do, worked out from its model: the setpoint takes a step, and halfway the load does. Limits of the output, friction in the valve and noise are not in it, so a real loop does worse.

| Constructor | About |
|---|---|
| `LoopResponse(ProcessModel model, PidSettings settings, double seconds = NaN)` | `seconds`: How long. NaN takes a time that suits the model, the same for all settings, so that they can be compared. |

| Property | Type | About |
|---|---|---|
| `IsStable` | `bool` |  |
| `Overshoot` | `double` | How far it goes over the new setpoint, in percent of the step. |
| `Points` | `IReadOnlyList<Point>` | The time in seconds, and the measured value in percent of the step. The load comes at half the time. |
| `Seconds` | `double` |  |
| `Sensitivity` | `double` | The maximum sensitivity Ms: how near the loop is to swinging on and on. From 1.2 to 2 is usual, and lower is calmer. The more of it, the less the process may change before the loop swings. |
| `SettlingTime` | `double` | Until the value stays within 5 % of the step, in seconds. NaN when it takes too long. |


## LoopTest

`sealed class LoopTest`

The test of one input or output from the terminal to the screen: known signals go in at a few points, and what is read is compared. Use it on the UI thread.

| Constructor | About |
|---|---|
| `LoopTest(IoKind kind, string name, SignalScale? scale = null, IEnumerable<double>? percents = null)` | `name`: The tag of the loop, such as "PT-101". `scale`: For an analog one. Not for a digital one. `percents`: Where to test. 0, 25, 50, 75 and 100 when left out. For hysteresis go down again too: 0, 50, 100, 50, 0. |

| Property | Type | About |
|---|---|---|
| `Detail` | `string?` | More about it, such as "Suction pressure, -A1 AI3". |
| `FinishedText` | `string` |  |
| `HasReading` | `bool` |  |
| `IsDigital` | `bool` |  |
| `IsFinished` | `bool` |  |
| `IsOutput` | `bool` |  |
| `Kind` | `IoKind` |  |
| `Name` | `string` |  |
| `Next` | `LoopPoint?` | The first point without a reading. Null when all have one. |
| `Note` | `string?` |  |
| `Points` | `IReadOnlyList<LoopPoint>` |  |
| `Reading` | `double` | What is read now, for `LoopTest.Take`. NaN, the default, when the app does not know: the tester types it then. |
| `ReadingText` | `string` |  |
| `Result` | `TestResult` | Failed as soon as one point failed. Passed when all did. |
| `ResultText` | `string` |  |
| `Scale` | `SignalScale?` |  |
| `TestedAt` | `DateTime?` |  |
| `TestedBy` | `string?` | Who signed the test. Null while nobody did. |
| `Tolerance` | `double` | How far a reading may be off, in percent of the range. 0.5 by default. Use what the maker of the sensor and the module promise together. |
| `Tone` | `Tone` |  |

| Method | About |
|---|---|
| `void Clear()` | Forgets all readings, to test again. |
| `void Finish(string by, DateTime? at = null)` | Signs the test. Every point has to have a reading; a failed test can be signed too. |
| `bool Take()` | Takes `LoopTest.Reading` for the next point. False without a reading, or when all points have one. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## LoopTestEventArgs

`sealed class LoopTestEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `LoopTestEventArgs(LoopTest test)` |  |

| Property | Type | About |
|---|---|---|
| `Test` | `LoopTest` |  |


## LoopTuning

`static class LoopTuning`

Works out settings for a controller.

| Method | About |
|---|---|
| `string NameOf(TuningRule rule)` (static) |  |
| `PidSettings? Propose(TuningRule rule, ProcessModel model, bool withDerivative = false, double closedLoopTime = NaN)` (static) | The settings that a rule gives, or null when it has none: `TuningRule.Simc` with a derivative time, or the two old rules without a dead time. |


## MachineSize

`enum MachineSize`

The size of a machine, as ISO 20816-3 divides them.

| Value | About |
|---|---|
| `Medium` | From 15 to 300 kW, or an electric motor with a shaft height from 160 to 315 mm. |
| `Large` | Above 300 kW, or an electric motor with a shaft height from 315 mm. |


## MoistAir

`sealed record MoistAir`

Air with water vapor in it, from -60 to 90 °C. It treats both as ideal gases, with the vapor pressure of Hyland and Wexler. Pressures are absolute, in bar.

| Property | Type | About |
|---|---|---|
| `DewPoint` | `double` | In °C: a colder surface gets wet, or frosted. NaN for air so dry that it is below -100 °C. |
| `Enthalpy` | `double` | In kJ for each kilogram of dry air, from dry air and liquid water of 0 °C. |
| `Humidity` | `double` | Relative humidity in percent. |
| `Pressure` | `double` |  |
| `Temperature` | `double` | In °C, as a dry thermometer shows it. |
| `VaporPressure` | `double` | The pressure of the vapor alone, in bar. |
| `Volume` | `double` | In cubic meters for each kilogram of dry air. |
| `Water` | `double` | Grams of water vapor for each kilogram of dry air. |
| `WetBulb` | `double` | What a wet thermometer shows, in °C. |

| Method | About |
|---|---|
| `MoistAir FromHumidity(double temperature, double humidity, double pressure = 1.01325)` (static) |  |
| `MoistAir FromWater(double temperature, double water, double pressure = 1.01325)` (static) |  |
| `MoistAir FromWetBulb(double temperature, double wetBulb, double pressure = 1.01325)` (static) | From a dry and a wet thermometer, in °C. |
| `MoistAir? Mix(MoistAir first, double firstMass, MoistAir second, double secondMass)` (static) | What comes of two streams of air that meet, such as outside and return air. Null when it is fog. |
| `double MostWater(double temperature, double pressure = 1.01325)` (static) | The water that air can hold, in g/kg of dry air. |
| `double PressureAt(double altitude)` (static) | The usual pressure at a height above the sea in meters, in bar. |
| `double SaturationPressure(double temperature)` (static) | The pressure of water vapor over water, or over ice below 0 °C, in bar. |

| Constant or field | About |
|---|---|
| `SeaLevel` | The usual pressure at sea level, in bar. Value: `1.01325`. |


## MotorMode

`enum MotorMode`

| Value | About |
|---|---|
| `Off` |  |
| `Hand` | The operator starts and stops it. |
| `Auto` | The controller starts and stops it. |


## MotorStart

`sealed class MotorStart`

The current of a motor from the moment it was switched on. Make one from a record of a soft starter or a meter, or let a `MotorStartLog` find the starts.

| Property | Type | About |
|---|---|---|
| `Highest` | `double` | The highest current, in amperes. |
| `RatedCurrent` | `double` |  |
| `Readings` | `IReadOnlyList<(double, double)>` | The seconds after the start, and the current in amperes. |
| `Result` | `MotorStartResult` |  |
| `RunUpTime` | `TimeSpan` | The time until the current was down to that of a running motor. Until now or the end for one that did not get there. |
| `Start` | `DateTime` |  |

| Method | About |
|---|---|
| `double UsedOf(TripCurve curve)` | How much of the way to a trip the start used, in %, for the earliest time of the curve. Each moment counts for its part of the time that its current may last, as relays with a memory add it up. |


## MotorStartLog

`sealed class MotorStartLog`

Finds the starts of a motor in the readings of its current, and says when they change: longer or higher than usual, too close to the trip curve, or without success. It needs a reading every tenth of a second or so while the motor starts. Use it from one thread.

| Constructor | About |
|---|---|
| `MotorStartLog(double ratedCurrent)` | `ratedCurrent`: In amperes. |

| Property | Type | About |
|---|---|---|
| `CalmTime` | `TimeSpan` | How long the current has to stay below that. Longer for a star-delta starter, whose current goes down once before it is switched over. Half a second to begin with. |
| `Capacity` | `int` | The oldest starts go first. 60 to begin with. |
| `LongestStart` | `TimeSpan` | A start that takes longer than this has stalled. A minute to begin with. |
| `Protection` | `TripCurve?` | When the relay or breaker of the motor trips. Null to compare with none. |
| `RatedCurrent` | `double` |  |
| `RunningLevel` | `double` | The current in rated currents below which the motor runs. 1.25 to begin with. |
| `Starts` | `IReadOnlyList<MotorStart>` |  |
| `WarningLevel` | `double` | The part of the trip curve in % that a start may use. 80 to begin with. |

| Method | About |
|---|---|
| `void Add(DateTime time, double current)` | Adds a reading in amperes. NaN is left out. |
| `void AddRange(IEnumerable<TrendPoint> readings)` |  |
| `IReadOnlyList<InstrumentFinding> Check()` | What a person should know about the last start, with the worst first. Empty when all is well. |

| Event | About |
|---|---|
| `Changed` | After readings that belong to a start. |


## MotorStartResult

`enum MotorStartResult`

How a start of a motor went.

| Value | About |
|---|---|
| `Starting` | It is still starting. |
| `Running` |  |
| `Stopped` | It was switched off before it ran, such as by its protection. |
| `Stalled` | The current stayed high for too long. |


## MotorState

`enum MotorState`

| Value | About |
|---|---|
| `NotKnown` | The machine does not say whether it runs. |
| `Stopped` |  |
| `NotReady` | Stopped, and it cannot start because a condition is missing or not known. |
| `Starting` |  |
| `Running` |  |
| `Stopping` |  |
| `DoesNotStart` | Asked to run, but it did not within the `UiMotorFaceplate.ResponseTime`. |
| `DoesNotStop` | Asked to stop, but it still runs. |
| `Tripped` |  |


## MotorThermalModel

`sealed class MotorThermalModel`

How warm a motor is, worked out from its current, as a thermal overload relay does it: at 100 % the relay trips. One body that heats up while the motor runs, and cools down slower while it stands still. It shows and foresees. It is no protection: that is for a relay. Use it from one thread.

| Constructor | About |
|---|---|
| `MotorThermalModel(double ratedCurrent, TimeSpan heatingTime, TimeSpan coolingTime)` | `ratedCurrent`: In amperes. `heatingTime`: The time constant while the motor runs. `coolingTime`: The time constant while it stands still. Without its fan a motor needs two to four times as long. |

| Property | Type | About |
|---|---|---|
| `CanStartIn` | `TimeSpan?` | How long it has to stand still until it can be started again without a trip. Zero when it can start now, and null when it never can or the start is not known. |
| `CoolingTime` | `TimeSpan` |  |
| `Current` | `double` | The last known current, in amperes. NaN before the first. |
| `HasSignal` | `bool` | False when the last reading had no current. The model goes on with the one before. |
| `HeatingTime` | `TimeSpan` |  |
| `HighestLevelToStart` | `double` | The highest level in % from which a start does not reach 100 %. Below 0 the motor is too weak for such a start, and NaN when the start is not known. |
| `History` | `IReadOnlyList<TrendPoint>` | The level in % over the time. |
| `IsRunning` | `bool` |  |
| `KeepFor` | `TimeSpan` | How long the levels stay in `MotorThermalModel.History`. Two hours to begin with. |
| `Level` | `double` | The warmth in %. A relay trips at 100. |
| `MaximumStarts` | `int` | How many starts the maker allows in an hour. 0 for no limit. |
| `Overload` | `double` | The current that just does not trip, in rated currents. 1.05 to begin with. |
| `RatedCurrent` | `double` |  |
| `StartTime` | `TimeSpan` |  |
| `StartingCurrent` | `double` | The current while it starts, in amperes, and for how long. With both the model says when the next start is possible. |
| `StartsInHour` | `int` | The starts in the last hour. |
| `Time` | `DateTime?` | The time of the last reading, also of one without a current. |
| `TripsIn` | `TimeSpan?` | The time until it trips at the current now. |
| `WarningLevel` | `double` | The level in % that is worth a warning. 90 to begin with. |

| Method | About |
|---|---|
| `void Add(DateTime time, double current)` | Adds the current now. The one before is taken for the time until now. NaN means that there is no signal. |
| `IReadOnlyList<InstrumentFinding> Check()` | What a person should know, with the worst first. Empty when all is well. |
| `MotorThermalModel FromTripTime(double ratedCurrent, double seconds, double coolingFactor = 3, double overload = 1.05)` (static) | A relay that trips from cold after some seconds at 7.2 times the rated current, such as 10 for the slowest one of class 10. |
| `double LevelAfter(TimeSpan time, double current)` | The level in % after some time at a current, from the level now. |
| `void SetLevel(double percent)` | Sets the level in %, such as the one that was saved, or that of the relay itself. |
| `TimeSpan? TimeToTrip(double current)` | The time until it trips when the current stays. Zero when it is at 100 % already, and null when it never trips. |

| Event | About |
|---|---|
| `Changed` |  |


## PanelBox

`sealed record PanelBox`

The outside of a panel, in millimeters, and how well it gives off heat.

| Constructor | About |
|---|---|
| `PanelBox(double Width, double Height, double Depth)` | The outside of a panel, in millimeters, and how well it gives off heat. |

| Property | Type | About |
|---|---|---|
| `CoveredSides` | `int` | How many of its two sides stand against another panel: 0, 1 or 2. |
| `Depth` | `double` |  |
| `Height` | `double` |  |
| `IsAgainstWall` | `bool` | The back is against a wall. |
| `IsTopCovered` | `bool` | There is a roof or another panel right above it. |
| `Surface` | `double` | The surface that gives off heat, in square meters. A covered side counts less than a free one, the top counts more, and the bottom does not count, as in IEC TR 60890. |
| `Transfer` | `double` | Watts for each square meter and kelvin. 5.5, the default, is usual for painted sheet steel in still air. Ask the maker for other materials. |
| `Width` | `double` |  |


## PanelHeat

`sealed class PanelHeat`

An estimate of how warm it gets in a closed panel, and what helps. It takes the air inside as one temperature, so near the top it is warmer. It does not replace the test or the calculation that a standard asks for.

| Constructor | About |
|---|---|
| `PanelHeat(PanelBox box, double outside, double maximumInside, params IEnumerable<HeatSource> sources)` | `box`: The panel. `outside`: The highest temperature around the panel, in °C. `maximumInside`: What the devices in it bear, in °C: the lowest of their data sheets. `sources`: What gets warm in it. |

| Property | Type | About |
|---|---|---|
| `Airflow` | `double` | What the fan moves with its filter in place, in m³/h. 0, the default, is a closed panel. |
| `Altitude` | `double` | Above the sea, in meters. A fan takes less heat away in thin air. |
| `Box` | `PanelBox` |  |
| `ColdestInside` | `double` | The coldest that it gets inside, in °C. NaN without `PanelHeat.ColdestOutside`. |
| `ColdestOutside` | `double` | What it cools down to around the panel, in °C, such as at night. NaN, the default, looks for no condensation or frost. |
| `Cooling` | `double` | What the cooler takes away at these temperatures, in watts. It holds `PanelHeat.MaximumInside`, and gets no colder. |
| `DewMargin` | `double` | How far the air inside stays above the dew point, in kelvin. 5 by default. |
| `DewPoint` | `double` | Of the air around the panel, in °C. NaN without a humidity. |
| `Heating` | `double` | What the heater against damp and frost gives, in watts. |
| `Humidity` | `double` | Relative humidity around the panel in percent, at `PanelHeat.Outside`. NaN, the default, looks for no condensation. |
| `Inside` | `double` | In °C, when everything has been on for hours. |
| `MaximumInside` | `double` |  |
| `MinimumInside` | `double` | The lowest that the devices bear, in °C. NaN, the default, for none. |
| `NeededAirflow` | `double` | The fan that keeps `PanelHeat.MaximumInside`, in m³/h. 0 when none is needed, and infinite when it is as warm outside. |
| `NeededCooling` | `double` | The cooler that keeps `PanelHeat.MaximumInside` in a closed panel, in watts. 0 when none is needed. |
| `NeededHeating` | `double` | The heater that keeps the panel dry and free of frost, in watts. 0 when none is needed, or when it is not known. |
| `Outside` | `double` |  |
| `Sources` | `IReadOnlyList<HeatSource>` |  |
| `Sun` | `double` | What the sun adds on the walls, in watts. |
| `WallTransfer` | `double` | What the walls give off for each kelvin, in watts. |
| `Watts` | `double` | All that the devices give off. |
| `WattsThroughWalls` | `double` | What the walls give off then, in watts. Below 0, heat comes in through them. |
| `WattsWhenCold` | `double` | What the devices give off then, in watts. 0, the default, is the worst: everything is off. |

| Method | About |
|---|---|
| `IReadOnlyList<InstrumentFinding> Check()` | What is not as it should be, and what helps. The worst first. |


## ParetoAnalysis

`sealed class ParetoAnalysis`

Sorts things by their size and says how much the largest make together. What is not above zero is left out.

| Constructor | About |
|---|---|
| `ParetoAnalysis(IEnumerable<ParetoItem> items, int maximumColumns = 2147483647)` | `maximumColumns`: With more things than this, the last column is the sum of the smallest. |

| Property | Type | About |
|---|---|---|
| `Columns` | `IReadOnlyList<ParetoColumn>` | The largest first. The rest is always last, also when it is larger. |
| `Count` | `int` | How many things there are, also those without a column of their own. |
| `Total` | `double` |  |

| Method | About |
|---|---|
| `int CountFor(double share)` | How many of the largest things it takes to make this share of all, from 0 to 1. |


## ParetoColumn

`sealed record ParetoColumn`

| Constructor | About |
|---|---|
| `ParetoColumn(string Name, double Value, double Share, double RunningShare, bool IsRest)` | `Share`: Of all, from 0 to 1. `RunningShare`: Of this column and all before it, from 0 to 1. `IsRest`: Whether it stands for all that had no column of their own. |

| Property | Type | About |
|---|---|---|
| `IsRest` | `bool` | Whether it stands for all that had no column of their own. |
| `Name` | `string` |  |
| `RunningShare` | `double` | Of this column and all before it, from 0 to 1. |
| `Share` | `double` | Of all, from 0 to 1. |
| `Value` | `double` |  |


## ParetoItem

`sealed record ParetoItem`

One thing that is compared in a `UiParetoChart`, such as a reason and how often it came.

| Constructor | About |
|---|---|
| `ParetoItem(string Name, double Value)` | One thing that is compared in a `UiParetoChart`, such as a reason and how often it came. |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Value` | `double` |  |

| Method | About |
|---|---|
| `IReadOnlyList<ParetoItem> Count(IEnumerable<string> names)` (static) | How often each name comes in a list. |


## PhaseOrder

`enum PhaseOrder`

Which phase comes after the first one.

| Value | About |
|---|---|
| `Unknown` |  |
| `Forward` |  |
| `Reverse` |  |


## Phasor

`sealed class Phasor`

A voltage or a current as an arrow: its size, and its angle in degrees, counterclockwise from the right. NaN means no signal.

| Constructor | About |
|---|---|
| `Phasor(string name, double magnitude = NaN, double angle = NaN, bool isCurrent = false)` | A voltage or a current as an arrow: its size, and its angle in degrees, counterclockwise from the right. NaN means no signal. |

| Property | Type | About |
|---|---|---|
| `Angle` | `double` |  |
| `IsCurrent` | `bool` | Currents have a scale of their own. |
| `Magnitude` | `double` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `void Set(double magnitude, double angle)` | Sets both in one step. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## PidSettings

`sealed record PidSettings`

The settings of a PI or PID controller in the standard form: output = gain × (off + the sum of off over the integral time + the derivative time × the speed of the measured value). A controller with another form needs other numbers.

| Constructor | About |
|---|---|
| `PidSettings(double Gain, double IntegralTime, double DerivativeTime = 0, bool IsDirect = false)` | The settings of a PI or PID controller in the standard form: output = gain × (off + the sum of off over the integral time + the derivative time × the speed of the measured value). A controller with another form needs other numbers. |

| Property | Type | About |
|---|---|---|
| `DerivativeTime` | `double` | In seconds. 0 for a PI controller. |
| `Gain` | `double` | Above zero, in units of the output for each unit measured. |
| `IntegralTime` | `double` | In seconds. |
| `IsDirect` | `bool` | More output when the measured value is too high, as for cooling. Otherwise more output when it is too low, as for heating. |
| `IsValid` | `bool` |  |


## PositionState

`enum PositionState`

How far the position is from the command.

| Value | About |
|---|---|
| `Unknown` | The position or the command is not known. |
| `InPlace` |  |
| `Moving` | On its way, or still within the `UiPositionIndicator.ResponseTime`. |
| `Stuck` | It did not move in that time, and it is not where it should be. |


## PowerDemand

`sealed class PowerDemand`

The mean power of each quarter of an hour, or of another period, as suppliers bill it. It says early where the period now will end. The periods begin with the clock: at 0:00, 0:15 and so on. The meter of the supplier can have a clock that is a little off.

| Constructor | About |
|---|---|
| `PowerDemand(TimeSpan? period = null)` | `period`: 15 minutes when it is left out. A whole number of them has to fit into a day. |

| Property | Type | About |
|---|---|---|
| `Expected` | `double` | The mean that this period will have when the power stays as it is now. |
| `Last` | `double` | The mean of the last whole period, in kW. NaN before the first one. |
| `Peak` | `double` | The highest mean of a whole period since the start, or since `PowerDemand.ResetPeak`. |
| `PeakAt` | `DateTime?` | When the period of `PowerDemand.Peak` began. |
| `Period` | `TimeSpan` |  |
| `SoFar` | `double` | The mean of the period now, so far. |

| Method | About |
|---|---|
| `void Add(DateTime time, double power)` | A new value of the power. It counts until the next one. A period with a gap, or without a signal for more than a tenth of it, does not count. |
| `void ResetPeak()` | Such as at the start of a new month. |

| Event | About |
|---|---|
| `Changed` | After a new value. |


## PowerLimits

`sealed record PowerLimits`

What a `PowerReadings` is compared with. NaN for what is not judged.

| Property | Type | About |
|---|---|---|
| `MaximumCurrent` | `double` | In A, such as the rating of the main switch. |
| `MaximumDemand` | `double` | In kW, for the mean of a `PowerDemand`. |
| `MaximumVoltageUnbalance` | `double` | In percent, of `PowerReadings.VoltageUnbalance`. 2 to begin with. |
| `MinimumPowerFactor` | `double` | Such as 0.9, where the supplier asks for it. |
| `NominalVoltage` | `double` | In V, to the neutral conductor. |
| `VoltageTolerance` | `double` | How far a voltage may be from the nominal one, in percent. 10 to begin with. |


## PowerPhase

`sealed class PowerPhase`

What a power meter measures on one phase. NaN is no signal.

| Constructor | About |
|---|---|
| `PowerPhase(string name)` | What a power meter measures on one phase. NaN is no signal. |

| Property | Type | About |
|---|---|---|
| `ActivePower` | `double` | In kW. Below zero when the power flows back to the supply. |
| `ApparentPower` | `double` | In kVA: the voltage times the current. |
| `Current` | `double` | In A. |
| `Name` | `string` |  |
| `PowerFactor` | `double` | The active power as a part of the apparent power, with harmonics in it. NaN without a load. |
| `ReactivePower` | `double` | In kvar. Above zero when the current lags, as with motors. |
| `Voltage` | `double` | In V, to the neutral conductor. |

| Method | About |
|---|---|
| `void Set(double voltage, double current, double activePower, double reactivePower = NaN)` | Sets all in one step. |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## PowerReadings

`sealed class PowerReadings`

The readings of a power meter in a supply with a neutral conductor, for one phase or more. Use it on the UI thread.

| Constructor | About |
|---|---|
| `PowerReadings(params string[] phases)` | `phases`: Left out, they are L1, L2 and L3. |

| Property | Type | About |
|---|---|---|
| `ActivePower` | `double` | All phases together, in kW. NaN when one of them has no signal. |
| `ApparentPower` | `double` | In kVA: the sum of the phases. With an uneven load some meters work it out in another way and show less. |
| `CurrentUnbalance` | `double` | The same for the currents. |
| `Energy` | `double` | The meter reading, in kWh. |
| `Frequency` | `double` | In Hz. |
| `Phases` | `IReadOnlyList<PowerPhase>` |  |
| `PowerFactor` | `double` |  |
| `ReactivePower` | `double` | In kvar. |
| `VoltageUnbalance` | `double` | How far the voltage that is furthest off is from their mean, in percent of the mean. It needs no angles, unlike `ThreePhase.Unbalance`, and gives nearly the same number. |

| Method | About |
|---|---|
| `IReadOnlyList<InstrumentFinding> Check(PowerLimits limits)` | What is not as it should be, the worst first. |

| Event | About |
|---|---|
| `PropertyChanged` | Raised for all properties at once. |


## PressureReference

`enum PressureReference`

What the numbers of a pressure count from.

| Value | About |
|---|---|
| `Gauge` | From the pressure of the air, as service gauges show it. |
| `Absolute` | From nothing. |


## ProcessCapability

`sealed class ProcessCapability`

How well a process keeps within what is wanted. The numbers mean something only for a steady process whose values have a normal distribution: look at the control chart and the histogram first.

| Constructor | About |
|---|---|
| `ProcessCapability(IEnumerable<double> values, double lower = NaN, double upper = NaN, double sigmaWithin = NaN)` | `values`: In the order they were measured. NaN is left out. `lower`: The smallest value that is good. NaN when there is no such limit. `upper`: The largest value that is good. NaN when there is no such limit. `sigmaWithin`: The standard deviation over a short time. NaN takes it from the differences between each value and the next. |

| Property | Type | About |
|---|---|---|
| `Count` | `int` |  |
| `Cp` | `double` | What the process could do in the middle between the limits. NaN without both limits. |
| `Cpk` | `double` | What it can do where it is now, to the nearer limit. Often at least 1.33 is asked for. |
| `Lower` | `double` |  |
| `Mean` | `double` |  |
| `OutsideShare` | `double` | The share of the values that were not good, from 0 to 1. |
| `Pp` | `double` | Like `ProcessCapability.Cp`, but with the slow changes in it: what it did. |
| `Ppk` | `double` | Like `ProcessCapability.Cpk`, but with the slow changes in it. |
| `Sigma` | `double` | The standard deviation of all values, with slow changes in it. |
| `SigmaWithin` | `double` | The standard deviation over a short time. |
| `Upper` | `double` |  |


## ProcessModel

`sealed record ProcessModel`

How a process answers: after the dead time it goes to its new value, fast at first and then slower. Many heating, cooling, flow and pressure loops are close to this. A tank level that rises on and on is not.

| Constructor | About |
|---|---|
| `ProcessModel(double Gain, double TimeConstant, double DeadTime)` | How a process answers: after the dead time it goes to its new value, fast at first and then slower. Many heating, cooling, flow and pressure loops are close to this. A tank level that rises on and on is not. |

| Property | Type | About |
|---|---|---|
| `DeadTime` | `double` | In seconds, before anything happens. |
| `Gain` | `double` | How much the measured value changes in the end, for each unit of the output. Below zero for cooling: more output, less temperature. |
| `IsValid` | `bool` |  |
| `TimeConstant` | `double` | In seconds: after it, 63 % of the change is done. |


## ProgramRun

`sealed class ProgramRun`

Goes through a `SetpointProgram` with the clock of this computer. It gives the `ProgramRun.Setpoint` and writes it nowhere: the app does, when `ProgramRun.PropertyChanged` comes. It ends with the app. What has to go on without the computer belongs in the controller. Use it on the UI thread.

| Constructor | About |
|---|---|
| `ProgramRun(SetpointProgram program, TimeProvider? clock = null)` |  |

| Property | Type | About |
|---|---|---|
| `Actual` | `double` | The measured value. The app sets it. NaN is no signal, and a step that waits for the value goes on waiting. |
| `Elapsed` | `TimeSpan` | The place in the program. It stands still while the run waits or is held. |
| `IsActive` | `bool` | Whether it has begun and is not at its end. |
| `Program` | `SetpointProgram` |  |
| `Remaining` | `TimeSpan` | Without the times of waiting. |
| `Segment` | `ProgramSegment` |  |
| `SegmentIndex` | `int` | The step, from 0. |
| `Setpoint` | `double` | What is wanted now. After the end, or a stop, it stays as it was last. |
| `State` | `ProgramState` |  |
| `Tolerance` | `double` | How close the measured value has to come for a step that waits. 1 to begin with. |
| `Trace` | `IReadOnlyList<(TimeSpan, double)>` | The measured values, with their place in the program. |

| Method | About |
|---|---|
| `void Hold()` | Stops the time. The setpoint stays. |
| `void Resume()` |  |
| `void Skip()` | Goes to the next step at once, also when it waits. After the last step the program is finished. |
| `void Start()` | Begins, or begins again after the end. |
| `void Stop()` | Ends it before its time. |
| `void Update()` | Looks at the clock. It does so by itself each second. |

| Event | About |
|---|---|
| `PropertyChanged` | Raised for all properties at once, about each second while it runs. |

| Constant or field | About |
|---|---|
| `LongestGap` | A longer time between two updates is not counted, such as when the computer slept. The program goes on from where it was. |


## ProgramSegment

`sealed record ProgramSegment`

One step of a `SetpointProgram`. The setpoint goes in a straight line to the target, or stays as it is without one.

| Constructor | About |
|---|---|
| `ProgramSegment(string name, TimeSpan duration, double? target = null)` | `target`: The setpoint at the end. Null keeps the one before. |

| Property | Type | About |
|---|---|---|
| `Duration` | `TimeSpan` |  |
| `IsJump` | `bool` | Goes to the target at once, and stays there for the duration. |
| `Name` | `string` |  |
| `Target` | `double?` |  |
| `WaitsForValue` | `bool` | The next step begins only when the measured value has come to the target. |


## ProgramState

`enum ProgramState`

What a `ProgramRun` does.

| Value | About |
|---|---|
| `Ready` |  |
| `Running` |  |
| `Waiting` | At the end of a step, until the measured value has come to the target. |
| `Held` | The user stopped the time for a while. |
| `Finished` |  |
| `Stopped` |  |


## PumpCurve

`sealed class PumpCurve`

The curves of a pump: a smooth line through the points of its data sheet. Outside of them it knows nothing, and gives NaN.

| Constructor | About |
|---|---|
| `PumpCurve(string name, IEnumerable<PumpPoint> points)` | `points`: Two or more, each with another flow. |

| Property | Type | About |
|---|---|---|
| `BestFlow` | `double` | The flow with the best efficiency, or NaN when the points have no efficiency. |
| `LargestFlow` | `double` |  |
| `Name` | `string` |  |
| `Points` | `IReadOnlyList<PumpPoint>` | From the smallest flow to the largest. |

| Method | About |
|---|---|
| `PumpPoint? At(double flow)` | All that is known at a flow, or null outside of the points. |
| `PumpCurve AtSpeed(double speed)` | The same pump at another speed, by the affinity laws: the flow goes with the speed, the head with its square and the power with its cube. The efficiency stays the same, which is too good at low speeds, and the needed NPSH goes with the square, which is only a rough guide. |
| `double HydraulicPower(double flow, double head, double density = 1000)` (static) | The power in kW that is in the liquid. |
| `PumpCurve InParallel(int count)` | Several of the same pump side by side: the flows add up. |
| `PumpCurve InSeries(int count)` | Several of the same pump one after the other: the heads add up. The NPSH is that of the first one. |
| `PumpPoint? WorkingPoint(SystemCurve system)` | Where the pump works against these pipes, or null when the curves do not meet. Where they meet more than once, it is the place with the largest flow at which the pump stays. |


## PumpDetail

`enum PumpDetail`

What the small chart below the head of a `UiPumpCurve` shows.

| Value | About |
|---|---|
| `None` |  |
| `Efficiency` |  |
| `Power` |  |
| `Npsh` |  |


## PumpPoint

`sealed record PumpPoint`

One point from the data sheet of a pump. What the sheet does not give stays NaN. Use the same units everywhere, such as m³/h, m and kW.

| Constructor | About |
|---|---|
| `PumpPoint(double Flow, double Head)` | One point from the data sheet of a pump. What the sheet does not give stays NaN. Use the same units everywhere, such as m³/h, m and kW. |

| Property | Type | About |
|---|---|---|
| `Efficiency` | `double` | From 0 to 1. |
| `Flow` | `double` |  |
| `Head` | `double` |  |
| `NpshRequired` | `double` | The NPSH that the pump needs, in the unit of the head. |
| `Power` | `double` | At the shaft or from the supply, as the data sheet says. |


## PushButtonAction

`enum PushButtonAction`

| Value | About |
|---|---|
| `Momentary` | On only while it is held, such as Start or Jog. |
| `Maintained` | One push for on, the next for off. |


## RecordDay

`sealed record RecordDay`

One day of a `TemperatureRecord`. Temperatures are in °C, and NaN when nothing is known.

| Constructor | About |
|---|---|
| `RecordDay(DateOnly Date, RecordState State, double Lowest, double Highest, double Mean, TimeSpan Outside, TimeSpan Known, RecordSignature? Signature)` | One day of a `TemperatureRecord`. Temperatures are in °C, and NaN when nothing is known. |

| Property | Type | About |
|---|---|---|
| `Date` | `DateOnly` |  |
| `Highest` | `double` |  |
| `Known` | `TimeSpan` | For how much of the day there are readings. |
| `Lowest` | `double` |  |
| `Mean` | `double` | Each reading counts for as long as it lasted. |
| `Outside` | `TimeSpan` | The time outside the limits, also when it was allowed. |
| `Signature` | `RecordSignature?` |  |
| `State` | `RecordState` |  |


## RecordSignature

`sealed record RecordSignature`

Who has looked at a day, and what they wrote.

| Constructor | About |
|---|---|
| `RecordSignature(string Person, DateTime Time, string? Remark = null)` | Who has looked at a day, and what they wrote. |

| Property | Type | About |
|---|---|---|
| `Person` | `string` |  |
| `Remark` | `string?` |  |
| `Time` | `DateTime` |  |


## RecordState

`enum RecordState`

How a day of a `TemperatureRecord` went.

| Value | About |
|---|---|
| `Good` |  |
| `Running` | The newest day, which is not over. |
| `Incomplete` | Too much of the day is not known. |
| `NoData` |  |
| `Deviation` | It was outside the limits for longer than allowed. |


## RecorderPaper

`enum RecorderPaper`

| Value | About |
|---|---|
| `Strip` | A strip that feeds down, away from the pens. The newest reading is at the top. |
| `Round` | A round chart, one `UiChartRecorder.Span` per turn, clockwise from the top. |


## Refrigerant

`sealed class Refrigerant`

The properties of a refrigerant, from tables. Pressures are absolute, in bar; temperatures in °C; enthalpy in kJ/kg and entropy in kJ/(kg·K), 200 and 1 for saturated liquid at 0 °C. Outside the tables the answer is NaN. Good for showing and checking, not for the design of pressure equipment.

| Property | Type | About |
|---|---|---|
| `All` (static) | `IReadOnlyList<Refrigerant>` | All that are built in. |
| `CriticalPressure` | `double` |  |
| `CriticalTemperature` | `double` |  |
| `HighestPressure` | `double` |  |
| `LowestPressure` | `double` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `double BubblePressure(double temperature)` |  |
| `double BubbleTemperature(double pressure)` | Where the first vapor bubble forms. For a blend this is below the `Refrigerant.DewTemperature`. NaN above the critical pressure. |
| `double DewPressure(double temperature)` |  |
| `double DewTemperature(double pressure)` | Where the last liquid is gone. |
| `double EnthalpyAtEntropy(double pressure, double entropy)` | The enthalpy at a pressure and an entropy, such as after a compression without losses. |
| `double Entropy(double pressure, double enthalpy)` |  |
| `Refrigerant Get(string name)` (static) |  |
| `double LiquidEnthalpy(double pressure, double temperature)` | Enthalpy of liquid. A temperature above the bubble point gives that of the bubble point. Above the critical pressure it is the same as `Refrigerant.VaporEnthalpy`. |
| `double Quality(double pressure, double enthalpy)` | The share of vapor, from 0 to 1. NaN when it is not wet. |
| `double Temperature(double pressure, double enthalpy)` |  |
| `double VaporEnthalpy(double pressure, double temperature)` | Enthalpy of vapor. A temperature below the dew point gives that of the dew point, so that a sensor that is a little wrong makes no liquid. |


## RefrigerantEntry

`sealed record RefrigerantEntry`

A line of a `RefrigerantLog`.

| Constructor | About |
|---|---|
| `RefrigerantEntry(DateOnly Date, RefrigerantWork Work, double Amount = 0)` | A line of a `RefrigerantLog`. |

| Property | Type | About |
|---|---|---|
| `Amount` | `double` | The refrigerant in kg that was put in or taken out. 0 for work without it. |
| `Date` | `DateOnly` |  |
| `IsSameLeak` | `bool` | It was put in for the same leak as the addition before, so both count as one. |
| `Person` | `string?` |  |
| `Remark` | `string?` |  |
| `Work` | `RefrigerantWork` |  |


## RefrigerantLog

`sealed class RefrigerantLog`

The book of a refrigeration circuit: what was put in and taken out, the leak rates that follow from it, and what has to be done by when. Amounts are in kg. Use it from one thread.

| Constructor | About |
|---|---|
| `RefrigerantLog(string name, string refrigerant, double fullCharge, LeakRules rules)` | `fullCharge`: The refrigerant in kg that the plant needs to work normally. |

| Property | Type | About |
|---|---|---|
| `Entries` | `IReadOnlyList<RefrigerantEntry>` | In the order of their dates. Entries of one day stay in the order in which they were added. |
| `FullCharge` | `double` |  |
| `IsCovered` | `bool` | Whether the plant is large enough for the rules. |
| `Method` | `LeakRateMethod` |  |
| `Name` | `string` |  |
| `Refrigerant` | `string` |  |
| `Rules` | `LeakRules` |  |

| Method | About |
|---|---|
| `void Add(RefrigerantEntry entry)` |  |
| `IReadOnlyList<InstrumentFinding> Check(DateOnly today)` | What a person should know, with the worst first. |
| `double LostBetween(DateOnly from, DateOnly to)` | What was lost from one day to another, both included, in kg: all that had to be added. |
| `IReadOnlyList<LeakRate> Rates()` | The leak rate at each addition, the oldest first. Additions for the same leak, and those of one day, are one. |
| `bool Remove(RefrigerantEntry entry)` |  |
| `IReadOnlyList<LeakTask> Tasks(DateOnly today)` | What has to be done after a leak rate that was too high. Empty when nothing is open. |
| `ReportTable ToTable(ChartUnits units = Metric)` | A row for each entry with its leak rate, for Excel or `ReportPages.Of`. |

| Event | About |
|---|---|
| `Changed` |  |


## RefrigerantWork

`enum RefrigerantWork`

What was done to a refrigeration circuit.

| Value | About |
|---|---|
| `Installation` | The first charge of a new plant. |
| `Addition` | Refrigerant was put in because it was missing. |
| `Removal` |  |
| `SeasonalRemoval` | Taken out for the season, to be put in again. |
| `SeasonalAddition` | Put in again after a `RefrigerantWork.SeasonalRemoval`. It is no leak when it is not more than was taken out within the last twelve months. |
| `Retrofit` | The charge after a change to another refrigerant. |
| `Inspection` | Somebody looked for leaks. |
| `Repair` |  |
| `FirstTest` | A repair was tested before refrigerant was put in, and was tight. |
| `FollowUpTest` | All repairs were tested again in normal operation, and were tight. |


## RefrigerationCycle

`sealed class RefrigerationCycle`

A simple refrigeration cycle with one compressor stage, from what a controller measures: evaporator, compressor, condenser or gas cooler, valve.

| Constructor | About |
|---|---|
| `RefrigerationCycle(Refrigerant refrigerant, double evaporatingPressure, double condensingPressure, double suctionTemperature, double liquidTemperature, double? dischargeTemperature = null)` | `refrigerant`: What is in it. `evaporatingPressure`: Absolute, in bar. Add 1.013 to that of a gauge. `condensingPressure`: Absolute, in bar. That of the gas cooler when it is above the critical pressure. `suctionTemperature`: Before the compressor. `liquidTemperature`: Before the valve. `dischargeTemperature`: After the compressor. Left out, the compression has no losses. |

| Property | Type | About |
|---|---|---|
| `Compression` | `double` | What the compressor gives to a kilogram, in kJ. |
| `Cooling` | `double` | What a kilogram takes up in the evaporator and the suction line, in kJ. |
| `Cop` | `double` | Cooling for each unit of compression, without motor losses, fans and pumps. |
| `IsValid` | `bool` | False when a pressure or a temperature is missing or outside the table, or when they do not fit together. |
| `IsentropicEfficiency` | `double` | The compression without losses as a share of the real one. Above 1 cannot be, unless the compressor is cooled or a sensor is wrong. |
| `Points` | `IReadOnlyList<CyclePoint>` |  |
| `Refrigerant` | `Refrigerant` |  |
| `Subcooling` | `double` | In kelvin. NaN above the critical pressure. |
| `Superheat` | `double` | In kelvin. Below 0 means that liquid may reach the compressor, or that a sensor is wrong. |


## RequestState

`enum RequestState`

What the machine says about a request.

| Value | About |
|---|---|
| `NotChecked` | The control does not know what the machine does. |
| `Waiting` | Asked, and still within the `UiOperatorControl.ResponseTime`. |
| `Confirmed` |  |
| `Failed` | The machine does something else than what was asked. |


## ScheduleDay

`class ScheduleDay`

What is wanted on one day.

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Periods` | `IReadOnlyList<SchedulePeriod>` | In order of time. They cannot overlap. Set the whole list to change it. |

| Method | About |
|---|---|
| `SchedulePeriod? PeriodAt(TimeSpan time)` | The period at a time. Its start belongs to it and its end does not. |

| Event | About |
|---|---|
| `Changed` |  |


## ScheduleException

`sealed class ScheduleException : ScheduleDay`

One or more dates on which its own periods count instead of those of the week, such as a holiday. Without periods all of it is off.

| Constructor | About |
|---|---|
| `ScheduleException(string name, DateOnly from, DateOnly? to = null, IEnumerable<SchedulePeriod>? periods = null)` |  |

| Property | Type | About |
|---|---|---|
| `From` | `DateOnly` |  |
| `To` | `DateOnly` | The last day. |


## SchedulePeriod

`sealed record SchedulePeriod`

A time of a day in which something is on, or has another value than usual. It ends at 24:00 at the latest: a night is in two days.

| Constructor | About |
|---|---|
| `SchedulePeriod(TimeSpan from, TimeSpan to, double value = 1)` | `from`: From 0:00. `to`: Up to 24:00, which is one day. `value`: 1 for something that is only on or off. |
| `SchedulePeriod(TimeOnly from, TimeOnly to, double value = 1)` |  |

| Property | Type | About |
|---|---|---|
| `From` | `TimeSpan` |  |
| `To` | `TimeSpan` |  |
| `Value` | `double` |  |


## ScopeChannel

`sealed class ScopeChannel`

One input of a `UiScope`. It keeps the newest samples. All channels of a scope start at the same moment. Use it on the UI thread.

| Constructor | About |
|---|---|
| `ScopeChannel(string name, double samplesPerSecond, int capacity = 1000000)` | `capacity`: How many samples are kept. The scope needs those of at least two screens. |

| Property | Type | About |
|---|---|---|
| `Count` | `long` | All samples since the start, also those that are no longer kept. |
| `IsShown` | `bool` |  |
| `Name` | `string` |  |
| `PerDivision` | `double` | What one division of the screen stands for, from bottom to top. |
| `Position` | `double` | Where 0 lies, in divisions above the middle. |
| `SamplesPerSecond` | `double` |  |
| `Unit` | `string` |  |

| Method | About |
|---|---|
| `void Add(ReadOnlySpan<Single> samples)` |  |
| `void Clear()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## ScopeState

`enum ScopeState`

| Value | About |
|---|---|
| `Stopped` |  |
| `Waiting` |  |
| `Triggered` |  |
| `FreeRunning` |  |


## SequenceEvent

`sealed class SequenceEvent`

Something that happened at a time.

| Constructor | About |
|---|---|
| `SequenceEvent(DateTime recordedAt, string name, string? state = null, SequenceSource? source = null)` | Something that happened at a time. |

| Property | Type | About |
|---|---|---|
| `IsTrip` | `bool` | Whether it stops something, so that it can be the reason of what follows. |
| `Name` | `string` |  |
| `RecordedAt` | `DateTime` |  |
| `Source` | `SequenceSource?` |  |
| `State` | `string?` |  |
| `Tag` | `string?` | The device, such as "-B1". |
| `Time` | `DateTime` | With the clock of its source put right. |
| `Title` | `string` |  |

| Method | About |
|---|---|
| `bool IsSurelyBefore(SequenceEvent other)` | Whether it surely came before the other one. |


## SequenceRow

`sealed class SequenceRow`

One line of a `UiEventSequence`.

| Property | Type | About |
|---|---|---|
| `After` | `TimeSpan` | From the event that the table counts from. Negative before it. |
| `AfterText` | `string` |  |
| `Event` | `SequenceEvent` |  |
| `Gap` | `TimeSpan?` | From the event before it. Null for the first. |
| `GapText` | `string` | With "≈" when the order is not certain. |
| `IsSure` | `bool` | Whether it surely came after the event before it. |
| `Mark` | `string?` | "First trip", or "Perhaps first". |
| `SourceName` | `string?` |  |
| `TimeText` | `string` |  |

| Event | About |
|---|---|
| `PropertyChanged` |  |


## SequenceSource

`sealed class SequenceSource`

Where events come from, such as a controller with a clock of its own. Events without a source count as from one clock.

| Constructor | About |
|---|---|
| `SequenceSource(string name)` | Where events come from, such as a controller with a clock of its own. Events without a source count as from one clock. |

| Property | Type | About |
|---|---|---|
| `ClockAhead` | `TimeSpan` | How much its clock is ahead of the others. It is taken off the times. Negative for one that is behind. |
| `Name` | `string` |  |
| `Uncertainty` | `TimeSpan` | How far its times can be off, either way. Events of different sources that are closer than both can be off have no certain order. |


## SetpointProgram

`sealed class SetpointProgram`

What a setpoint does over time, such as to cool down, hold and defrost. It has no clock: a `ProgramRun` or a controller goes through it.

| Constructor | About |
|---|---|
| `SetpointProgram(string name, double start, params IEnumerable<ProgramSegment> segments)` | `start`: The setpoint before the first step. |

| Property | Type | About |
|---|---|---|
| `Duration` | `TimeSpan` | Without the times of waiting. |
| `Name` | `string` |  |
| `Segments` | `IReadOnlyList<ProgramSegment>` |  |
| `Start` | `double` |  |

| Method | About |
|---|---|
| `TimeSpan EndOf(int segment)` |  |
| `int SegmentAt(TimeSpan elapsed)` | The step at a time. A step begins at its start, and the last one has no end. |
| `TimeSpan StartOf(int segment)` | When a step begins, counted from the start of the program. |
| `double TargetOf(int segment)` | The setpoint at the end of a step. |
| `double ValueAt(TimeSpan elapsed)` | The setpoint at a time. Before the start and after the end it stays as it is there. |
| `double ValueBefore(int segment)` | The setpoint before a step. |


## SignalReading

`record struct SignalReading`

| Constructor | About |
|---|---|
| `SignalReading(double Value, SignalState State)` | `Value`: In the unit of the value. NaN when the signal says nothing about it. |

| Property | Type | About |
|---|---|---|
| `HasValue` | `bool` |  |
| `State` | `SignalState` |  |
| `Value` | `double` | In the unit of the value. NaN when the signal says nothing about it. |


## SignalScale

`abstract class SignalScale`

What an electrical signal means, such as 4 to 20 mA for 0 to 10 bar, or the resistance of a Pt100 for a temperature. It works both ways, and does not change.

| Property | Type | About |
|---|---|---|
| `Format` | `string` | .NET number format of the value. |
| `HasRaw` | `bool` |  |
| `IsLinear` | `bool` | Whether the range can be any, as for a transmitter. A sensor has its own curve. |
| `Name` | `string` | For the user, such as "4–20 mA" or "Pt100". |
| `RawHigh` | `double` | What an analog input makes of `SignalScale.SignalHigh`, such as 27648. |
| `RawLow` | `double` | What an analog input makes of `SignalScale.SignalLow`, such as 0. NaN, the default, for no such number. |
| `SignalFormat` | `string` |  |
| `SignalHigh` | `double` |  |
| `SignalLow` | `double` |  |
| `SignalUnit` | `string` |  |
| `Unit` | `string?` |  |
| `ValueHigh` | `double` |  |
| `ValueLow` | `double` | The value at `SignalScale.SignalLow`. It can be the larger one, for a signal that falls when the value rises. |

| Method | About |
|---|---|
| `SignalScale FourToTwenty(double low = 0, double high = 100, string? unit = "%", double rawLow = NaN, double rawHigh = NaN)` (static) | 4 to 20 mA. From 3.8 to 20.5 mA it is a measured value, and at 3.6 mA and below or 21 mA and above it is a failure, as in NAMUR NE 43. |
| `SignalScale Linear(string signalUnit, double signalLow, double signalHigh, double low = 0, double high = 100, string? unit = "%", double rawLow = NaN, double rawHigh = NaN)` (static) |  |
| `double PercentOf(double signal)` | Where a signal lies between its ends, in percent. |
| `SignalScale Platinum(double ohmsAtZero = 100, double low = NaN, double high = NaN, bool fahrenheit = false)` (static) | A platinum sensor by the equation of IEC 60751, from -200 to 850 °C. |
| `double RawFor(double signal)` | What the analog input makes of a signal. NaN without `SignalScale.RawLow` and `SignalScale.RawHigh`. |
| `SignalReading Read(double signal)` |  |
| `double SignalFor(double value)` | The signal for a value. NaN for one that a sensor cannot have. |
| `double SignalForRaw(double raw)` |  |
| `string SignalText(double signal)` |  |
| `string StateText(SignalState state)` | The state in words, such as "Broken wire". |
| `SignalScale Thermocouple(ThermocoupleType type, double low = NaN, double high = NaN, double coldEnd = NaN, bool fahrenheit = false)` (static) | A thermocouple of the given type. See `Thermocouple`. |
| `string ValueText(double value)` |  |
| `SignalScale WithValues(double low, double high, string? unit)` | The same signal for another range. Only for a linear scale. |


## SignalState

`enum SignalState`

| Value | About |
|---|---|
| `None` |  |
| `Good` |  |
| `Below` | A little below the range, but still a measured value. |
| `Above` | A little above the range, but still a measured value. |
| `FailedLow` | So low that it says nothing about the value, such as 0 mA of a 4 to 20 mA signal. |
| `FailedHigh` | So high that it says nothing about the value. |


## SparklineKind

`enum SparklineKind`

| Value | About |
|---|---|
| `Line` |  |
| `Columns` |  |


## SpectrumBand

`sealed class SpectrumBand`

What a receiver screen shares: the range in view, the tuned frequency, the filter and the sweeps. Give the same one to a `UiSpectrum` and a `UiWaterfall`, and bind a `UiFrequencyReadout` or a `UiKnob` to `SpectrumBand.Frequency`. All frequencies are in Hz. Use it on the UI thread.

| Property | Type | About |
|---|---|---|
| `Center` | `double` | The middle of the range in view. |
| `FilterHigh` | `double` | The upper edge of the filter, from the tuned frequency. |
| `FilterLow` | `double` | The lower edge of the filter, from the tuned frequency. Below 0 for AM and the lower sideband. |
| `Frequency` | `double` | The tuned frequency. The view follows when it leaves the range. |
| `High` | `double` |  |
| `Low` | `double` |  |
| `MaximumFrequency` | `double` |  |
| `MaximumSpan` | `double` | How far one can zoom out, such as the sample rate of the receiver. |
| `MinimumFrequency` | `double` |  |
| `MinimumSpan` | `double` |  |
| `Newest` | `SpectrumSweep?` | The sweep that came last. |
| `Span` | `double` | How wide the range in view is. |
| `Step` | `double` | How far the wheel and the arrow keys tune, and what a click rounds to. |

| Method | About |
|---|---|
| `void Add(SpectrumSweep sweep)` | Shows a new measurement. Several times a second is usual. |
| `void SetFilter(double low, double high)` |  |
| `string Text(double frequency)` (static) | A frequency as receivers show it, such as 7.100.000. |
| `void TuneBy(int steps)` | Tunes up, or down with a number below 0. |
| `void TuneTo(double frequency)` | Tunes to the nearest whole step. |
| `void ZoomBy(double factor, double? around = null)` | Shows a smaller range with a factor above 1. The frequency given stays in its place on the screen. |

| Event | About |
|---|---|
| `PropertyChanged` |  |
| `SweepAdded` | `SpectrumBand.Newest` has it. |


## SpectrumMarker

`class SpectrumMarker : Freezable`

A named frequency on a spectrum, such as a station.

| Property | Type | About |
|---|---|---|
| `Frequency` | `double` | In Hz. Default: `NaN`. |
| `Name` | `string` |  |


## SpectrumSweep

`sealed class SpectrumSweep`

The levels of one measurement over a range of frequencies. They are copied, so the caller can use its array again.

| Constructor | About |
|---|---|
| `SpectrumSweep(double low, double high, ReadOnlySpan<Single> levels, DateTime? time = null)` | `low`: Where the first level begins, in Hz. `high`: Where the last level ends, in Hz. `levels`: In dB or dBm, evenly spread from low to high. `time`: When it was measured. Leave out for now. |

| Property | Type | About |
|---|---|---|
| `High` | `double` |  |
| `Levels` | `ReadOnlySpan<Single>` |  |
| `Low` | `double` |  |
| `Time` | `DateTime` |  |

| Method | About |
|---|---|
| `double LevelAt(double frequency)` | The level at a frequency, or NaN outside the sweep. |


## StateTrack

`sealed class StateTrack`

The states of one motor or valve over time, for a `UiStateTimeline`. It keeps the newest `StateTrack.Capacity` changes. Use it on the UI thread.

| Constructor | About |
|---|---|
| `StateTrack(string name, int capacity = 10000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `Name` | `string` |  |
| `State` | `string?` | The state at `StateTrack.Until`. Null for unknown. |
| `Until` | `DateTime?` | When something was last heard. Nothing is known about later. |

| Method | About |
|---|---|
| `void Add(DateTime time, string? state)` | The state at a time. It lasts until another is added, so add it again now and then to show that it still is. Null when the state is not known. |
| `void Clear()` |  |
| `TimeSpan TimeIn(string state, DateTime from, DateTime to)` | How long it was in a state, such as the running hours of a motor. |
| `int TimesInto(string state, DateTime from, DateTime to)` | How often it went into a state, such as the starts of a motor. |

| Event | About |
|---|---|
| `Changed` |  |


## StepRecorder

`sealed class StepRecorder`

Collects the samples of a step test while it runs. Use it on the UI thread.

| Property | Type | About |
|---|---|---|
| `Samples` | `IReadOnlyList<TuningSample>` |  |

| Method | About |
|---|---|
| `void Add(DateTime time, double output, double measured)` | Values without a signal, and a time that goes back, are left out. |
| `void Clear()` |  |
| `StepTest ToTest()` | What is known so far. |


## StepTest

`sealed class StepTest`

A test in which the controller is in manual, everything stands still, and the output takes one step. It finds the `ProcessModel` that comes closest to what was measured, by least squares.

| Constructor | About |
|---|---|
| `StepTest(IEnumerable<TuningSample> samples)` | `samples`: In the order of their time, from a little before the step until the value stands still again. Those without a signal are left out. |

| Property | Type | About |
|---|---|---|
| `Fit` | `double` | From 0 to 1: how much of what happened the model explains. Below 0.9 the test is not good enough: something else moved the value, or the process is of another kind. |
| `IsGood` | `bool` | Whether proposals from this test are worth trying. |
| `IsLongEnough` | `bool` | Whether the test went on until the value had nearly reached its end. Before that, the gain and the time constant are guesses. |
| `Model` | `ProcessModel?` | Null when the output did not change, or nothing came of it. |
| `Samples` | `IReadOnlyList<TuningSample>` |  |
| `StartValue` | `double` | The measured value before the step. |

| Method | About |
|---|---|
| `IReadOnlyList<double> Modelled()` | What the model says at the time of each sample. |


## SystemCurve

`sealed record SystemCurve`

What the pipes ask for: a head that is always there, and a part that grows with the square of the flow.

| Constructor | About |
|---|---|
| `SystemCurve(double staticHead, double flow, double head)` | `staticHead`: Without flow, such as the height difference. 0 in a closed circuit. `flow`: Of a known point, such as the design point. `head`: Of the same point. |

| Property | Type | About |
|---|---|---|
| `Flow` | `double` |  |
| `Head` | `double` |  |
| `StaticHead` | `double` |  |

| Method | About |
|---|---|
| `double HeadAt(double flow)` |  |


## TemperatureDeviation

`sealed record TemperatureDeviation`

A time outside the limits that was longer than allowed.

| Constructor | About |
|---|---|
| `TemperatureDeviation(DateTime From, DateTime? To, bool IsTooWarm, double Extreme, TimeSpan Duration)` | A time outside the limits that was longer than allowed. |

| Property | Type | About |
|---|---|---|
| `Duration` | `TimeSpan` | Up to the newest reading while it is still going on. |
| `Extreme` | `double` | The worst reading, in °C. |
| `From` | `DateTime` |  |
| `IsTooWarm` | `bool` |  |
| `To` | `DateTime?` | Null while it is still going on. |


## TemperatureRecord

`sealed class TemperatureRecord`

The temperatures of a room, a cabinet or a truck, day by day, as food safety plans such as HACCP ask for: the lowest, the highest and the mean, how long it was outside the limits, and who looked at it. Give it the readings in the order of time, in local time. Use it from one thread.

| Constructor | About |
|---|---|
| `TemperatureRecord(string name, double minimum, double maximum)` | `minimum`: The lowest temperature allowed, in °C. NaN for none. `maximum`: The highest temperature allowed, in °C. NaN for none. |

| Property | Type | About |
|---|---|---|
| `AllowedMissing` | `TimeSpan` | How much of a day may be unknown before it is marked as incomplete. An hour to begin with. |
| `AllowedTime` | `TimeSpan` | How long it may be outside the limits at a time, such as for a defrost or a delivery. Half an hour to begin with. |
| `Deviations` | `IReadOnlyList<TemperatureDeviation>` | The times outside the limits that were longer than `TemperatureRecord.AllowedTime`, the oldest first. |
| `FirstDay` | `DateOnly?` |  |
| `Item` | `RecordDay` |  |
| `LastDay` | `DateOnly?` |  |
| `LongestGap` | `TimeSpan` | When readings are further apart than this, nothing is known of the time between them. An hour to begin with. |
| `Maximum` | `double` |  |
| `Minimum` | `double` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `void Add(DateTime time, double temperature)` | Adds a reading in °C. NaN means that the sensor gave none. |
| `void AddRange(IEnumerable<TrendPoint> readings)` |  |
| `UiReport CreateReport(DateOnly from, DateOnly to, ChartUnits units = Metric, string? title = null)` | A record to print and sign: the limits, a row for each day, and each time outside the limits that was too long. |
| `IReadOnlyList<RecordDay> DaysBetween(DateOnly from, DateOnly to)` | The days from one to another, both included. A day without readings is there too, as someone has to explain it. |
| `void Sign(DateOnly day, string person, string? remark = null, DateTime? time = null)` | Notes that someone has looked at a day. A second signature takes the place of the first. |
| `ReportTable ToTable(DateOnly from, DateOnly to, ChartUnits units = Metric)` | A row for each day, for Excel or `ReportPages.Of`. |

| Event | About |
|---|---|
| `Changed` | After new readings and signatures. |


## TestResult

`enum TestResult`

| Value | About |
|---|---|
| `Open` |  |
| `Passed` |  |
| `Failed` |  |


## Thermocouple

`static class Thermocouple`

Voltage and temperature of thermocouples. The numbers are the reference functions on ITS-90 from NIST Standard Reference Database 60, which is NIST Monograph 175.

| Method | About |
|---|---|
| `double Celsius(ThermocoupleType type, double millivolts, double coldEnd = 0)` (static) | The temperature of the hot end in °C, for a voltage in mV and the temperature of the cold end. NaN outside of the range. |
| `double Maximum(ThermocoupleType type)` (static) |  |
| `double Millivolts(ThermocoupleType type, double celsius)` (static) | The voltage in mV with the cold end at 0 °C. NaN outside of the range. |
| `double Minimum(ThermocoupleType type)` (static) | In degrees Celsius, the lowest temperature for which the voltage is given. |


## ThermocoupleType

`enum ThermocoupleType`

| Value | About |
|---|---|
| `B` |  |
| `E` |  |
| `J` |  |
| `K` |  |
| `N` |  |
| `R` |  |
| `S` |  |
| `T` |  |


## ThreePhase

`static class ThreePhase`

What three phasors of a three-phase supply say together.

| Method | About |
|---|---|
| `PhaseOrder Order(Phasor a, Phasor b, Phasor c)` (static) | Forward when the second phase comes a third of a turn after the first. Unknown without a signal, or when neither order is clear. |
| `double PowerFactor(Phasor voltage, Phasor current)` (static) | The cosine of the angle between a voltage and its current. Harmonics are not in it, and it is negative when the power flows back. |
| `double Unbalance(Phasor a, Phasor b, Phasor c)` (static) | The unbalance in percent: the negative-sequence part over the positive one, or the other way around in the reverse order. NaN when it is unknown. |


## TimelineState

`class TimelineState : Freezable`

How a `UiStateTimeline` shows a state.

| Property | Type | About |
|---|---|---|
| `IsIdle` | `bool` | True for a thin line in place of a bar, as for a motor that is off. |
| `Name` | `string` | As in `StateTrack.Add`. |
| `Tone` | `Tone` | Default: `Accent`. |


## TreemapItem

`sealed class TreemapItem`

A part of a `UiTreemap`. With parts of its own, its value is their sum.

| Constructor | About |
|---|---|
| `TreemapItem(string name, double value = NaN)` |  |
| `TreemapItem(string name, IEnumerable<TreemapItem> items)` |  |

| Property | Type | About |
|---|---|---|
| `Items` | `ObservableCollection<TreemapItem>` |  |
| `Name` | `string` |  |
| `Value` | `double` | Counts only without parts. Zero, less, and no number take no room. |

| Event | About |
|---|---|
| `Changed` | After a value or a list of parts changed, here or in a part below. |


## TrendPoint

`record struct TrendPoint`

A reading. `Double.NaN` is a gap in the line.

| Constructor | About |
|---|---|
| `TrendPoint(DateTime Time, double Value)` | A reading. `Double.NaN` is a gap in the line. |

| Property | Type | About |
|---|---|---|
| `Time` | `DateTime` |  |
| `Value` | `double` |  |


## TrendSeries

`sealed class TrendSeries`

A named line of a `UiTrendChart`. Keeps the newest `TrendSeries.Capacity` points. Use it on the UI thread.

| Constructor | About |
|---|---|
| `TrendSeries(string name, int capacity = 10000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `ColorSlot` | `int?` | Color slot, 0 to 7. A chart picks a free one, and the series keeps it when others come and go. |
| `Count` | `int` |  |
| `Item` | `TrendPoint` |  |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `void Add(DateTime time, double value)` |  |
| `void AddRange(IEnumerable<TrendPoint> points)` |  |
| `void Clear()` |  |
| `IEnumerator<TrendPoint> GetEnumerator()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## TriggerMode

`enum TriggerMode`

| Value | About |
|---|---|
| `Auto` | Shows the newest samples when no trigger comes for a while. |
| `Normal` | Keeps the last picture until the next trigger. |
| `Single` | Stops after one trigger. Set `UiScope.IsRunning` to wait for another. |


## TriggerSlope

`enum TriggerSlope`

| Value | About |
|---|---|
| `Rising` |  |
| `Falling` |  |


## TripCurve

`sealed class TripCurve`

When a breaker, fuse or relay trips: points of current in amperes and time in seconds, from its data sheet. Most have a band, from the earliest to the latest time. Between two points a curve is straight on logarithmic scales.

| Constructor | About |
|---|---|
| `TripCurve(string name, IEnumerable<Point> earliest, IEnumerable<Point>? latest = null)` | `name`: Such as "Q1, 16 A". `earliest`: The curve before which it does not trip. The currents do not go down, but two times may have the same current. `latest`: The curve after which it has tripped. Leave it out for a device with one curve. |

| Property | Type | About |
|---|---|---|
| `Earliest` | `IReadOnlyList<Point>` |  |
| `Latest` | `IReadOnlyList<Point>` | Empty for a device with one curve. |
| `Name` | `string` |  |

| Method | About |
|---|---|
| `TripCurve FromMultiples(string name, double ratedCurrent, IEnumerable<Point> earliest, IEnumerable<Point>? latest = null)` (static) | For curves given in multiples of the rated current. |
| `string TextAt(double current)` | The times at a current in words, such as "4 s to 12 s". |
| `(double, double) TimesAt(double current)` | The earliest and the latest time to trip at a current that stays the same. Infinite below the first point of the curve, where it is not known to trip, and NaN above the last one, where the curve says nothing. |


## TuningEventArgs

`sealed class TuningEventArgs : EventArgs`

| Constructor | About |
|---|---|
| `TuningEventArgs(TuningProposal proposal)` |  |

| Property | Type | About |
|---|---|---|
| `Proposal` | `TuningProposal` |  |


## TuningProposal

`sealed record TuningProposal`

Settings from one rule, or those the controller has now, with what the loop would do with them.

| Constructor | About |
|---|---|
| `TuningProposal(string Name, PidSettings Settings, LoopResponse Response, TuningRule? Rule = null)` | Settings from one rule, or those the controller has now, with what the loop would do with them. |

| Property | Type | About |
|---|---|---|
| `BehaviorText` | `string` |  |
| `DerivativeText` | `string` |  |
| `Description` | `string` |  |
| `GainText` | `string` |  |
| `IntegralText` | `string` |  |
| `Name` | `string` |  |
| `OvershootText` | `string` |  |
| `Response` | `LoopResponse` |  |
| `Rule` | `TuningRule?` |  |
| `Settings` | `PidSettings` |  |
| `SettlingText` | `string` |  |
| `Tone` | `Tone` |  |


## TuningRule

`enum TuningRule`

The published ways to get settings from a `ProcessModel`.

| Value | About |
|---|---|
| `Simc` | S. Skogestad, "Simple analytic rules for model reduction and PID controller tuning", Journal of Process Control 13, 2003. Calm, and quick enough for most loops. Gives no derivative time for these processes. |
| `Lambda` | Lambda tuning, also called IMC: D. E. Rivera, M. Morari and S. Skogestad, "Internal Model Control. 4. PID Controller Design", Industrial and Engineering Chemistry Process Design and Development 25, 1986. You choose how fast it is. |
| `CohenCoon` | G. H. Cohen and G. A. Coon, "Theoretical Consideration of Retarded Control", Transactions of the ASME 75, 1953. Quick, and swings. |
| `ZieglerNichols` | The reaction curve of J. G. Ziegler and N. B. Nichols, "Optimum Settings for Automatic Controllers", Transactions of the ASME 64, 1942. Quick, and swings. |


## TuningSample

`record struct TuningSample`

One moment of a step test.

| Constructor | About |
|---|---|
| `TuningSample(double Seconds, double Output, double Measured)` | One moment of a step test. |

| Property | Type | About |
|---|---|---|
| `Measured` | `double` | Such as the room temperature. |
| `Output` | `double` | Of the controller, such as the valve in percent. It keeps this value until the next sample. |
| `Seconds` | `double` | From any start. |


## UiAlarmHistory

`class UiAlarmHistory : UiTable`

Table of alarm records: when each was raised, acknowledged and cleared. Search, filters and sorting work as in any `UiTable`.

| Property | Type | About |
|---|---|---|
| `Records` | `IEnumerable<AlarmRecord>?` | An `AlarmLog`'s records, or stored ones. |


## UiAlarmPanel

`class UiAlarmPanel : Control`

Alarm tiles in fixed places. An alarm flashes until it is acknowledged, by its tile or all at once. For display only: acknowledging resets nothing in the equipment.

| Property | Type | About |
|---|---|---|
| `Alarms` | `ObservableCollection<AlarmItem>` |  |
| `AllowAcknowledgeAll` | `bool` | False hides the button, so that each alarm has to be acknowledged on its own. Default: `True`. |
| `AllowShelve` | `bool` | Lets the user shelve an alarm for some time, in the right-click menu of its tile. Off by default, as not every site allows it. |
| `Columns` | `int` | Default: `4`. |
| `Flash` | `double` | Strength of the flashing parts, 0 to 1. One value for the panel, so that its tiles flash together. Default: `1`. |
| `Label` | `string?` | Default: `"Alarms"`. |
| `Operator` | `string?` | Who is at the panel. Recorded with each acknowledgement and shelving; the panel does not check it. |
| `ShelveTimes` | `IList<TimeSpan>` | The times to choose from: 15 minutes, 1 hour and 8 hours to begin with. |
| `Summary` | `string` |  |
| `Unacknowledged` | `int` |  |

| Method | About |
|---|---|
| `void Acknowledge(params IReadOnlyList<AlarmItem> alarms)` |  |
| `void AcknowledgeAll()` |  |

| Event | About |
|---|---|
| `Acknowledged` | Raised after someone acknowledged alarms on this panel, for logging or to pass it on to the controller. |

| Constant or field | About |
|---|---|
| `AcknowledgeAllCommand` | Acknowledges every alarm that needs it. |


## UiAlarmStatistics

`class UiAlarmStatistics : UiChart`

How well the alarms serve the operator: the numbers of `AlarmStatistics` with their goals, and how many alarms came in each 10 minutes, with the floods marked. Give it a `UiAlarmStatistics.Log` or stored `UiAlarmStatistics.Records`.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `End` | `DateTime?` | The end of the period. Null, the default, for now. |
| `Goals` | `AlarmGoals?` | Null for the numbers to begin with. |
| `Log` | `AlarmLog?` | Follows a log. When the log does not reach back over the whole `UiAlarmStatistics.Period`, the statistics begin with `AlarmLog.CompleteSince`. |
| `Period` | `TimeSpan` | How far back. One day to begin with, and at least 10 minutes. Default: `1.00:00:00`. |
| `Records` | `IEnumerable<AlarmRecord>?` | Stored history, when there is no `UiAlarmStatistics.Log`. It has to reach back over the whole `UiAlarmStatistics.Period`, or the mean is too low. |
| `Statistics` | `AlarmStatistics?` | As last worked out. Null without a log and records. |

| Method | About |
|---|---|
| `void Refresh()` | Works it out again at once. It does so by itself every 10 seconds and when alarms come. |

| Event | About |
|---|---|
| `StatisticsChanged` | After `UiAlarmStatistics.Statistics` was worked out again, such as to fill a `UiParetoChart`. |


## UiBarChart

`class UiBarChart : UiChart`

Compares one measure across items, as columns from zero.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Items` | `ObservableCollection<BarItem>` |  |


## UiBulletGraph

`class UiBulletGraph : UiStraightGauge`

A bar for the value on shaded ranges, such as poor, fair and good, with a line across at the target. It says more in less room than a dial. The target is the `UiGauge.Setpoint`.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |


## UiBusStatus

`class UiBusStatus : UiInstrument`

The devices on a line, with how fast each answers and how often it does not. For finding a bad wire, a wrong address or a line that is too busy.

Its height follows the number of devices, so put it in a `ScrollViewer` when there are many.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Devices` | `IEnumerable<DeviceStatus>?` | The devices, such as the `ConnectionStatus.Devices` of a connection. New ones show by themselves when the list tells about them. |
| `MaximumFailures` | `double` | In percent of the last `DeviceStatus.RecentCount` questions: more without an answer are a warning. 5 by default. Default: `5`. |
| `SlowAfter` | `double` | In milliseconds: a mean above this is slow. NaN, the default, judges none. Default: `NaN`. |
| `Summary` | `string` | One line, such as "3 of 4 answer". |

| Method | About |
|---|---|
| `InstrumentFinding Judge(DeviceStatus device)` | What the control says about a device. |


## UiCapacityStages

`class UiCapacityStages : UiInstrument`

The stages of a compressor pack, a fan wall or a heater: which ones run, how much they give together, and how much is asked for. It switches nothing.

| Property | Type | About |
|---|---|---|
| `Available` | `double` | What the stages without a fault or a lock can give. |
| `Description` | `string` |  |
| `Format` | `string` | .NET number format of the capacity. Default: `"0.#"`. |
| `IsShort` | `bool` | More is asked for than the stages can give now. |
| `Requested` | `double` | What the controller asks for, in the unit of the sizes. NaN, the default, when it is not known. Default: `NaN`. |
| `Running` | `double` | What the stages give now. NaN while one of them is not known. |
| `Stages` | `ObservableCollection<CapacityStage>` |  |
| `Total` | `double` | All sizes together. |
| `Unit` | `string?` | Of the sizes. Give the sizes in percent when the real ones are not known. Default: `"kW"`. |


## UiCauseEffect

`class UiCauseEffect : UiInstrument`

The table of causes and effects of a plant: causes in rows, effects in columns, and a letter where one leads to the other. It shows what was tested, what is active now, and which effect did not come. For display only: the interlocks themselves belong in the controller. In a ScrollViewer the names stay in view.

| Property | Type | About |
|---|---|---|
| `AllowEdit` | `bool` | Lets the user add and remove links, with Space or the right-click menu. |
| `AllowTest` | `bool` | Lets the user note what a test showed, with + and - or the right-click menu. |
| `CauseWidth` | `double` | The room for the names of the causes. Default: `240`. |
| `CellHeight` | `double` | Default: `28`. |
| `CellWidth` | `double` | Default: `40`. |
| `Description` | `string` |  |
| `EffectHeight` | `double` | The room for the names of the effects, which stand upright. Default: `190`. |
| `Matrix` | `CauseEffectMatrix?` |  |
| `SelectedCause` | `CauseEffectItem?` |  |
| `SelectedEffect` | `CauseEffectItem?` |  |
| `SelectedLink` | `CauseEffectLink?` |  |
| `Tester` | `string?` | The name that is noted with a test. |

| Event | About |
|---|---|
| `FieldActivated` | After a double click on a field, or Enter. The app can ask for the letters and the delay there. |


## UiChart

`abstract class UiChart : UiInstrument`

Base of the charts: one value axis, limits, and a tooltip that follows the mouse or the arrow keys.

| Property | Type | About |
|---|---|---|
| `Format` | `string` | Default: `"0.##"`. |
| `Limits` | `FreezableCollection<ChartLimit>` |  |
| `Maximum` | `double` | Upper end of the axis. NaN, the default, fits it to the data. Default: `NaN`. |
| `Minimum` | `double` | Lower end of the axis. NaN, the default, fits it to the data. Default: `NaN`. |
| `TipBrush` | `Brush?` | Background of the tooltip. Default: `#FFFFFFFF`. |
| `Unit` | `string?` |  |


## UiChartRecorder

`class UiChartRecorder : UiChart`

Paper chart recorder with up to four pens that share one scale.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Paper` | `RecorderPaper` | Default: `Strip`. |
| `PaperBrush` | `Brush?` | Default: `#FFFFFFF0`. |
| `PaperInkBrush` | `Brush?` | Default: `#FF696969`. |
| `PaperLineBrush` | `Brush?` | Default: `#FFD3D3D3`. |
| `Series` | `ObservableCollection<TrendSeries>` | One series per pen. |
| `Span` | `TimeSpan` | Time on the visible strip, or per turn of a round chart. A day by default. Default: `1.00:00:00`. |
| `ViewTime` | `DateTime?` | The time to look back at: the strip's top end, or a time on the round chart to show. Null, the default, follows the newest reading. |

| Method | About |
|---|---|
| `void ShowLive()` | Follows the newest reading. |
| `void ShowNext()` | Shows the paper after this one, and follows the newest reading again when that is it. |
| `void ShowPrevious()` | Shows the paper before this one, down to the oldest reading. |

| Constant or field | About |
|---|---|
| `MaxPens` | Value: `4`. |


## UiCompressorEnvelope

`class UiCompressorEnvelope : UiChart`

Compressor operating envelope: condensing over evaporating temperature, with up to 15 zones that each have their own limitations, and the operating point. It only shows; protecting the compressor is the controller's job.

Zones are told apart by number, as 15 colors could not be. Where zones overlap, the later one counts.

| Property | Type | About |
|---|---|---|
| `Condensing` | `double` | Condensing (saturated discharge) temperature now. NaN, the default, is no signal. Default: `NaN`. |
| `CurrentZone` | `EnvelopeZone?` | The zone the compressor runs in. Null outside the envelope and without a signal; see `UiCompressorEnvelope.IsOutside`. |
| `Description` | `string` |  |
| `Evaporating` | `double` | Evaporating (saturated suction) temperature now. NaN, the default, is no signal. Default: `NaN`. |
| `EvaporatingMaximum` | `double` | Default: `NaN`. |
| `EvaporatingMinimum` | `double` | Ends of the evaporating axis. NaN, the default, fits them to the zones. Minimum and Maximum do the same for condensing. Default: `NaN`. |
| `IsOutside` | `bool` | There is a reading, and it is in no zone. |
| `ShowZoneTable` | `bool` | Lists all zones and their limitations beside the chart, or below it when narrow. Default: `True`. |
| `Zones` | `ObservableCollection<EnvelopeZone>` | Numbered from 1 in this order. |

| Method | About |
|---|---|
| `void SetOperatingPoint(double evaporating, double condensing)` | Sets both temperatures as one step, so that `UiCompressorEnvelope.CurrentZoneChanged` never sees half of a move. |
| `void ShowZones(IEnumerable<EnvelopeZone> zones)` | Puts these zones in place of the ones shown. |

| Event | About |
|---|---|
| `CurrentZoneChanged` |  |

| Constant or field | About |
|---|---|
| `MaxZones` | Value: `15`. |


## UiControlChart

`class UiControlChart : UiChart`

Tells whether a process is steady: its values one after another, with the limits that chance alone hardly ever goes over. Points that belong to a sign of change are marked. Not for the limits that a customer sets; for those see `UiHistogram`.

| Property | Type | About |
|---|---|---|
| `BaseCount` | `int` | How many points from the start the limits are worked out from. 0, the default, takes all. Default: `0`. |
| `ControlLimits` | `ControlLimits?` | Null, the default, works them out from the points. Better are limits from a time when all was well, which then stay as they are. |
| `Description` | `string` |  |
| `IsSteady` | `bool?` | No sign of a change. Null when it is not known. |
| `Points` | `ObservableCollection<ControlPoint>` |  |
| `Rules` | `ControlRules` | Default: `Usual`. |
| `ShowLast` | `int` | Shows only the newest points. The signs are still looked for in all of them. 0, the default, shows all. Default: `0`. |
| `Signals` | `IReadOnlyList<ControlSignal>` |  |
| `UsedLimits` | `ControlLimits?` | The limits on show, or null with too few points. |

| Event | About |
|---|---|
| `SignalFound` | When a point brings a sign that was not there before. |


## UiDefrostView

`class UiDefrostView : UiChart`

One defrost of a `DefrostLog` over time, with the ones before it as faint lines, and how long each of the last ones took. Click a column, or press Page Up and Page Down, to see another one.

| Property | Type | About |
|---|---|---|
| `CompareCount` | `int` | How many of the defrosts before it are shown as faint lines. 0 for none. Default: `5`. |
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is wrong with the last defrosts, whichever is on show. |
| `Log` | `DefrostLog?` |  |
| `Selected` | `Defrost?` | The defrost to show. Null, the default, is the last one. |
| `Units` | `ChartUnits` | Default: `Metric`. |


## UiEnergyCalendar

`class UiEnergyCalendar : UiChart`

The energy use of a year as colors.

| Property | Type | About |
|---|---|---|
| `Colors` | `ColorScale` | Default: `Heat`. |
| `Description` | `string` |  |
| `SelectedDay` | `DateOnly?` | The day that was clicked, or chosen with Enter. Null for none. |
| `ShownYear` | `int` | The year on show. |
| `Total` | `double` | What was used in the year on show, as far as it is known. |
| `Use` | `EnergyUse?` |  |
| `View` | `EnergyCalendarView` | Default: `Days`. |
| `Year` | `int` | 0, the default, is the last year that something is known of. Default: `0`. |


## UiEnergyFlow

`class UiEnergyFlow : UiChart`

Where energy comes from and where it goes, as bands that are as wide as the energy is much (a Sankey diagram).

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Flow` | `EnergyFlow?` | Set a new one to show new values. |
| `SelectedName` | `string?` | The place that the user clicked. Its bands stand out. A click on the same place takes it back. |


## UiEventSequence

`class UiEventSequence : UiTable`

The table of what happened, to the millisecond, such as after a trip: how long after the first trip each event came, and how long after the one before it. Search, filters and export work as in any `UiTable`.

| Property | Type | About |
|---|---|---|
| `ChosenEvent` | `SequenceEvent?` | The event of the selected row. |
| `Sequence` | `EventSequence?` |  |
| `Summary` | `string` | Which trip came first, in a sentence. |
| `Zero` | `SequenceEvent?` | The event that the times count from. Null, the default, for the first trip, or the first event when there is no trip. |

| Method | About |
|---|---|
| `void CountFromSelected()` | Counts the times from the selected event. When they already do, from the first trip again. |


## UiFaceplate

`class UiFaceplate : Control`

Front of one control loop: measured value with setpoint, output, and Auto or Manual. It shows and asks; the controlling is done elsewhere.

| Property | Type | About |
|---|---|---|
| `DeviationText` | `string` | The measured value less the setpoint, in words. |
| `Format` | `string` | Default: `"0.0"`. |
| `HighLimit` | `double` | Default: `NaN`. |
| `IsReadOnly` | `bool` |  |
| `Label` | `string?` | The name of the loop, such as "Cold room 1". |
| `LowLimit` | `double` | Default: `NaN`. |
| `Maximum` | `double` | Default: `100`. |
| `Measured` | `double` | NaN for no signal. Default: `NaN`. |
| `Minimum` | `double` | Start of the scale of the measured value. Default: `0`. |
| `Mode` | `ControllerMode` | Default: `Auto`. |
| `Output` | `double` | In percent. Only in Manual can it be changed here. Default: `0`. |
| `Setpoint` | `double` | Default: `0`. |
| `Step` | `double` | What a drag of the setpoint rounds to. Default: `1`. |
| `Unit` | `string?` |  |


## UiFrequencyReadout

`class UiFrequencyReadout : RangeBase`

A frequency in Hz as large digits. Each can be changed by itself: with the wheel over it, or after a click with the up and down arrows or a number key.

| Property | Type | About |
|---|---|---|
| `AccentBrush` | `Brush?` | The line below the digit that the keys change. Default: `#FF4682B4`. |
| `SecondaryBrush` | `Brush?` | The unit and the zeros in front. Default: `#FF808080`. |
| `SelectedDigit` | `int` | The digit that the keys change: 0 for 1 Hz, 3 for 1 kHz, 6 for 1 MHz. Default: `3`. |


## UiGauge

`abstract class UiGauge : UiInstrument`

Base of the instruments that show one value on a scale. `Double.NaN` means no signal.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Format` | `string` | .NET number format of the value. Default: `"0.#"`. |
| `HasSignal` | `bool` |  |
| `Maximum` | `double` | Default: `100`. |
| `Minimum` | `double` | Default: `0`. |
| `Ranges` | `FreezableCollection<InstrumentRange>` | Where ranges overlap, the last one counts. |
| `Setpoint` | `double` | The wanted value, marked on the scale. NaN for none. Default: `NaN`. |
| `StateText` | `string` | The range's name, "Over range", "Under range", "No signal", or empty. Default: `"No signal"`. |
| `Tone` | `Tone` | The tone of the range the value is in. Default: `Neutral`. |
| `Unit` | `string?` |  |
| `Value` | `double` | Default: `NaN`. |
| `ValueText` | `string` |  |


## UiHarmonicsChart

`class UiHarmonicsChart : UiChart`

The harmonics of a current or voltage in percent, against limits that the app sets.

| Property | Type | About |
|---|---|---|
| `AmplitudeUnit` | `string?` | The unit of `UiHarmonicsChart.Amplitudes`, for the tooltip. Default: `"A"`. |
| `Amplitudes` | `IReadOnlyList<double>?` | The fundamental first, then the second harmonic and so on. NaN has no signal. Set a new list to show new values. |
| `Description` | `string` |  |
| `Distortion` | `double` | The total distortion in percent, or NaN. |
| `DistortionLimit` | `double` | The highest total distortion in percent. NaN for none. Default: `NaN`. |
| `OrderLimits` | `ObservableCollection<HarmonicLimit>` | A mark above the column of each order that has a limit. The library has no limits of its own. |
| `OrdersAboveLimit` | `IReadOnlyList<int>` | The orders above their limit. |
| `Reference` | `double` | What 100 % is. NaN, the default, takes the fundamental. Some limits are for the highest load current instead. Default: `NaN`. |


## UiHeatExchangerProfile

`class UiHeatExchangerProfile : UiChart`

The temperatures of both sides of a heat exchanger along its way, over the heat, with the place where they come closest.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Exchange` | `HeatExchange?` | Set a new one to show new values. |
| `Heat` | `double` | What goes over, in kW. NaN, the default, shows the heat in percent. Default: `NaN`. |
| `SmallestDifference` | `double` | Warns when the two sides come closer than this, in kelvin. NaN, the default, for none. Default: `NaN`. |


## UiHeatMap

`class UiHeatMap : UiChart`

A grid of values as colors, with the numbers in the fields when there is room, such as the temperatures at the shelves of a cold room.

| Property | Type | About |
|---|---|---|
| `Colors` | `ColorScale` | Default: `Heat`. |
| `ColumnNames` | `IReadOnlyList<string>?` |  |
| `Description` | `string` |  |
| `RowNames` | `IReadOnlyList<string>?` |  |
| `ShowNumbers` | `bool` | Writes the numbers into the fields when they fit. Default: `True`. |
| `Values` | `double[]?` | Rows from top to bottom, then columns. NaN is a place without a value. After changing numbers in the same array, call InvalidateVisual. |


## UiHistogram

`class UiHistogram : UiChart`

How often values come, with the limits that are wanted and how well the process keeps them.

| Property | Type | About |
|---|---|---|
| `Capability` | `ProcessCapability?` | Null without values, or while the lower limit is not below the upper one. |
| `ColumnCount` | `int` | About how many columns. 0, the default, takes a number that suits the values. The columns always have round ends. Default: `0`. |
| `Columns` | `IReadOnlyList<(double, double, int)>` | The lower end, the upper end and the count of each column. A value on a border belongs to the upper one. |
| `Description` | `string` |  |
| `LowerWanted` | `double` | The smallest value that is good. NaN, the default, for none. Default: `NaN`. |
| `NeededCpk` | `double` | Warns when Cpk is less. 1.33 to begin with, which is often asked for. NaN for none. Default: `1.33`. |
| `ShowNormal` | `bool` | The curve of a normal distribution with the same mean and the same spread, to compare with. Default: `True`. |
| `SigmaWithin` | `double` | The standard deviation over a short time, for Cp and Cpk. NaN, the default, takes it from the differences between each value and the next. Default: `NaN`. |
| `UpperWanted` | `double` | The largest value that is good. NaN, the default, for none. Default: `NaN`. |
| `Values` | `IReadOnlyList<double>?` | In the order they were measured. NaN is left out. Set a new list to show new values. |


## UiInstrument

`abstract class UiInstrument : Control`

Base of the gauges, indicators and charts. They draw themselves, with brushes the theme's style supplies.

| Property | Type | About |
|---|---|---|
| `AccentBrush` | `Brush?` | Default: `#FF4682B4`. |
| `DangerBrush` | `Brush?` | Default: `#FFFF0000`. |
| `Description` | `string` | The reading and its state in words, for screen readers. |
| `Label` | `string?` | What is measured, such as "Suction pressure". Also the name screen readers use. |
| `LineBrush` | `Brush?` | Default: `#FF808080`. |
| `SecondaryBrush` | `Brush?` | Default: `#FF808080`. |
| `SuccessBrush` | `Brush?` | Default: `#FF008000`. |
| `TrackBrush` | `Brush?` | Default: `#FFD3D3D3`. |
| `WarningBrush` | `Brush?` | Default: `#FFFFA500`. |


## UiInterlockList

`class UiInterlockList : Control`

Shows why a machine does not start: every condition it needs, with those that are missing, and the one that stopped it. For display only: the interlocks themselves belong in the controller.

| Property | Type | About |
|---|---|---|
| `Interlocks` | `Interlocks` |  |
| `Label` | `string?` | Default: `"Conditions"`. |
| `OnlyOpen` | `bool` | Leaves out the conditions that are met or bypassed. |

| Event | About |
|---|---|
| `ItemActivated` | After a click on a condition, or Enter. The app can show the device on its drawing. |

| Constant or field | About |
|---|---|
| `ClearFirstCommand` | Forgets what stopped the machine. |


## UiIoModule

`class UiIoModule : Control`

The inputs and outputs of a controller or module, with a lamp or a value for each, its fault, and whether it is forced. For commissioning and for finding faults.

| Property | Type | About |
|---|---|---|
| `AllowForce` | `bool` | Lets the user ask for a channel to be forced, in its right-click menu. Off by default. It acts on real equipment, past the program and its interlocks: ask the user first in `UiIoModule.ForceRequested`. |
| `Channels` | `ObservableCollection<IoChannel>` |  |
| `Detail` | `string?` | More about it, such as its type or address. |
| `GroupWidth` | `double` | Of the list for each kind of channel. As many stand side by side as there is room for. Default: `280`. |
| `Groups` | `IReadOnlyList<IoChannelGroup>` | The channels by their kind. |
| `IsOnline` | `bool?` | Whether the module answers. Null, the default, shows nothing about it. |
| `Label` | `string?` | The tag of the module, such as "-A1". |
| `Summary` | `string` | One line, such as "Online, 1 fault, 2 forced". |
| `SummaryTone` | `Tone` | Default: `Neutral`. |

| Event | About |
|---|---|
| `ChannelActivated` | After a click on a channel, or Enter. The app can show its wire on the drawing. |
| `ForceRequested` | The user wants to force a channel or give it back. The module changes nothing itself: write it to the controller, and set `IoChannel.IsForced` from what it reports. |


## UiKnob

`class UiKnob : RangeBase`

A round knob that is turned by dragging, with the wheel or with the arrow keys, in steps of `RangeBase.SmallChange`. It goes from the minimum to the maximum like that of a volume, or with `UiKnob.ChangePerTurn` round and round like that of a tuning dial.

| Property | Type | About |
|---|---|---|
| `AccentBrush` | `Brush?` | Default: `#FF4682B4`. |
| `ChangePerTurn` | `double` | How much one whole turn changes the value, for a knob without a start and an end. 0 for one that has them. Default: `0`. |
| `TrackBrush` | `Brush?` | Default: `#FFD3D3D3`. |


## UiLed

`class UiLed : UiInstrument`

Single status lamp with a label. Off is a hollow lamp, so that on and off differ without color.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `HasSignal` | `bool` | False when nobody knows the state. The lamp is then a dashed ring and says "No signal", whatever `UiLed.IsOn` is. Default: `True`. |
| `IsBlinking` | `bool` | Flashes once a second while on, and draws a ring. When Windows animations are off, there is only the ring. |
| `IsOn` | `bool` |  |
| `LampSize` | `double` | Default: `14`. |
| `OffText` | `string` | Default: `"Off"`. |
| `OnText` | `string` | State shown after the label, such as "Running". Empty shows none. Default: `"On"`. |
| `Shape` | `LedShape` | Default: `Round`. |
| `Tone` | `Tone` | Default: `Success`. |


## UiLedBar

`class UiLedBar : UiStraightGauge`

Row of lamps that light up to the value. Each lamp has the color of its own range.

| Property | Type | About |
|---|---|---|
| `HoldPeak` | `bool` | Keeps the lamp of the highest value lit until `UiLedBar.ResetPeak`. |
| `LitSegments` | `int` | Lamps lit now. Any value above the minimum lights the first. |
| `Peak` | `double` | Default: `NaN`. |
| `Segments` | `int` | Default: `20`. |

| Method | About |
|---|---|
| `void ResetPeak()` |  |


## UiLinearGauge

`class UiLinearGauge : UiStraightGauge`

Bar on a straight scale.


## UiLogicAnalyzer

`class UiLogicAnalyzer : UiInstrument`

Many on/off signals over the same time, to see which one came first and how long each one lasted. It has a trigger and two cursors. For the slow states of a machine take `UiStateTimeline`, and for voltages `UiScope`.

| Property | Type | About |
|---|---|---|
| `CursorA` | `double` | In seconds from the trigger. Default: `0`. |
| `CursorB` | `double` | Default: `0.01`. |
| `Description` | `string` |  |
| `DisplayBrush` | `Brush?` | Default: `#FF000000`. |
| `IsRunning` | `bool` | False keeps the picture. The user can still zoom and move in all that was recorded. Default: `True`. |
| `Offset` | `double` | How far the user moved the picture away from the trigger, in seconds. Default: `0`. |
| `Recording` | `LogicRecording?` |  |
| `Seconds` | `double` | How much time the picture shows. Default: `0.1`. |
| `SelectedChannel` | `LogicChannel?` | The one that the left and right keys walk along. |
| `ShowCursors` | `bool` |  |
| `State` | `ScopeState` |  |
| `TriggerChannel` | `LogicChannel?` | The channel whose change starts the picture. Null for the first. |
| `TriggerMode` | `TriggerMode` | Default: `Auto`. |
| `TriggerPlace` | `double` | Where the trigger is in the picture, from 0 at the left to 1. Default: `0.2`. |
| `TriggerSlope` | `TriggerSlope` | Rising for off to on. Default: `Rising`. |
| `TriggerTime` | `double` | When the trigger of the picture came, by the clock of the recording. NaN without a picture. |


## UiLoopCheck

`class UiLoopCheck : Control`

The sheet for the test of one input or output: what to put in at each point, what should be read, what is read, the error, and whether it is good enough. It ends with a name and a date.

| Property | Type | About |
|---|---|---|
| `IsReadOnly` | `bool` |  |
| `Test` | `LoopTest?` |  |
| `Tester` | `string?` | The name to sign with. It stays for the next test. |

| Event | About |
|---|---|
| `Finished` | After the user signed. The app can store the test and show the next one. |

| Constant or field | About |
|---|---|
| `TakeCommand` | Takes the present reading for the next point. |
| `FinishCommand` | Signs the test with `UiLoopCheck.Tester`. |
| `ClearCommand` | Forgets all readings. |


## UiLoopTuning

`class UiLoopTuning : Control`

Settings for a PI or PID controller from a step test: the test with the model found from it, the settings that known rules give, and what the loop would do with each. It writes nothing to a controller.

| Property | Type | About |
|---|---|---|
| `Advice` | `string` | What to think of the test, in words. |
| `AdviceTone` | `Tone` | Default: `Neutral`. |
| `CanUse` | `bool` | Whether the user may ask for settings to be used. Default: `True`. |
| `ClosedLoopTime` | `double` | In seconds, how fast the loop has to be. See `LoopTuning.Propose`. NaN, the default, leaves it to the rules. Default: `NaN`. |
| `Current` | `PidSettings?` | What the controller has now, to compare with. |
| `KnownModel` | `ProcessModel?` | Used instead of the model from the test. |
| `Label` | `string?` |  |
| `Model` | `ProcessModel?` |  |
| `ModelText` | `string` |  |
| `OutputUnit` | `string?` | Default: `"%"`. |
| `Proposals` | `IReadOnlyList<TuningProposal>` | Those of the rules, and the current settings first when there are any. |
| `Selected` | `TuningProposal?` |  |
| `Test` | `StepTest?` |  |
| `Unit` | `string?` | Of the measured value. |
| `WithDerivative` | `bool` | PID instead of PI. Noise in the measured value makes the output of a PID controller restless. |

| Event | About |
|---|---|
| `UseRequested` | The user wants the controller to have these settings. Ask first, and write them to the controller. |

| Constant or field | About |
|---|---|
| `UseCommand` | Raises `UiLoopTuning.UseRequested` for the selected proposal. |


## UiManifoldGauge

`class UiManifoldGauge : UiInstrument`

The two gauges of a refrigeration technician: the pressures of both sides with the temperature that belongs to each, superheat and subcooling. What it gets is in °C and in bar absolute, as everywhere in this library.

| Property | Type | About |
|---|---|---|
| `AirPressure` | `double` | The pressure of the air, in bar, for `PressureReference.Gauge`. That of sea level by default; `MoistAir.PressureAt` has that of other heights. Default: `1.01325`. |
| `CondensingTemperature` | `double` | The bubble temperature of the high side, in °C, from which subcooling counts. NaN above the critical pressure. |
| `Description` | `string` |  |
| `EvaporatingTemperature` | `double` | The dew temperature of the low side, in °C. |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is worth a look, the worst first. |
| `HighMaximum` | `double` | The end of the high scale, in bar absolute. NaN, the default, follows the refrigerant. Default: `NaN`. |
| `HighPressure` | `double` | On the liquid or discharge side, in bar absolute. Default: `NaN`. |
| `LiquidTemperature` | `double` | Of the liquid line, in °C. Default: `NaN`. |
| `LowMaximum` | `double` | The end of the low scale, in bar absolute. NaN, the default, follows the refrigerant. Default: `NaN`. |
| `LowPressure` | `double` | On the suction side, in bar absolute. Default: `NaN`. |
| `PressureRatio` | `double` | The high pressure divided by the low one, both absolute. |
| `Reference` | `PressureReference` | What the shown pressures count from. The properties are absolute all the same. Default: `Gauge`. |
| `Refrigerant` | `Refrigerant?` | In XAML its name is enough: `Refrigerant="R134a"`. |
| `Subcooling` | `double` | In kelvin. |
| `SubcoolingFrom` | `double` | The least subcooling that is wanted, in kelvin. NaN, the default, warns only when there is none. Default: `NaN`. |
| `SubcoolingTo` | `double` | Default: `NaN`. |
| `SuctionTemperature` | `double` | Of the suction line, in °C. Default: `NaN`. |
| `Superheat` | `double` | In kelvin. |
| `SuperheatFrom` | `double` | The least superheat that is wanted, in kelvin. NaN, the default, warns only when there is none. Default: `NaN`. |
| `SuperheatTo` | `double` | Default: `NaN`. |
| `Units` | `ChartUnits` | Default: `Metric`. |


## UiMotorFaceplate

`class UiMotorFaceplate : Control`

Front of one motor, pump or fan: whether it runs, Off, Hand or Auto, its speed, its current against the rated one, and why it tripped. It shows and asks; starting, stopping and protecting is done by the controller.

Never use it for an emergency stop.

| Property | Type | About |
|---|---|---|
| `CanSetSpeed` | `bool` |  |
| `Current` | `double` | In amperes. NaN for no signal. Default: `NaN`. |
| `HasRating` | `bool` |  |
| `HasSpeed` | `bool` | False for a motor without a drive. Default: `True`. |
| `Interlocks` | `Interlocks?` | What the motor needs before it starts. Start is not possible while one is missing or not known. The controller has to check them too. |
| `IsReadOnly` | `bool` |  |
| `IsRequested` | `bool` | In Hand, whether the operator wants it to run. Bind it to the command of the machine. It goes back to false when the motor trips or a condition goes missing, so that nothing starts by itself when that is over. |
| `IsRunning` | `bool?` | What the machine reports. Null, the default, when it does not say. |
| `Label` | `string?` | The name of the motor, such as "Condenser fan 1". |
| `LoadText` | `string` | The current in words, with its share of the rated one. |
| `MaximumSpeed` | `double` | Default: `60`. |
| `MinimumSpeed` | `double` | The lowest speed the operator can ask for. The scale starts at 0 all the same, because a motor that stands still is there. Default: `0`. |
| `Mode` | `MotorMode` | When the operator changes it to Hand, a motor that runs is asked to go on. Default: `Auto`. |
| `RatedCurrent` | `double` | In amperes, from the nameplate. NaN, the default, shows the current without a scale. Default: `NaN`. |
| `ResponseTime` | `TimeSpan` | How long the machine may take to start or stop. Default: `00:00:05`. |
| `Speed` | `double` | NaN for no signal. Default: `NaN`. |
| `SpeedSetpoint` | `double` | NaN for none. In Hand the operator can drag it. Default: `NaN`. |
| `SpeedUnit` | `string?` | Default: `"Hz"`. |
| `State` | `MotorState` | Default: `NotKnown`. |
| `StateText` | `string` | Default: `"No signal"`. |
| `StateTone` | `Tone` | Default: `Neutral`. |
| `Trip` | `string?` | Why the motor tripped, such as "Overload". Null or empty when it did not. |

| Event | About |
|---|---|
| `ResetRequested` | The operator wants to reset the trip. Clear `UiMotorFaceplate.Trip` when the controller says that it is gone. |

| Constant or field | About |
|---|---|
| `StartCommand` | Asks the motor to run. Only in Hand. |
| `StopCommand` | Asks the motor to stop. Only in Hand; `MotorMode.Off` stops it always. |
| `ResetCommand` | Asks the controller to reset the trip. |


## UiMotorStart

`class UiMotorStart : UiChart`

A start of a `MotorStartLog`: the current over the time, the starts before it as faint lines, and when the protection trips. Click a column, or press Page Up and Page Down, to see another start.

| Property | Type | About |
|---|---|---|
| `CompareCount` | `int` | How many of the starts before it are shown as faint lines. 0 for none. Default: `5`. |
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is wrong with the last start, whichever is on show. |
| `Log` | `MotorStartLog?` |  |
| `Selected` | `MotorStart?` | The start to show. Null, the default, is the last one. |


## UiOperatorControl

`abstract class UiOperatorControl : UiInstrument`

Base of the switches and buttons that ask a machine for something, and check that it did it.

| Property | Type | About |
|---|---|---|
| `ResponseTime` | `TimeSpan` | How long the machine may take. Default: `00:00:03`. |
| `State` | `RequestState` | Default: `NotChecked`. |

| Event | About |
|---|---|
| `StateChanged` |  |


## UiPanelHeat

`class UiPanelHeat : UiInstrument`

How warm it gets in a panel: the estimate of a `PanelHeat`, what gives off the heat, and what helps.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is not as it should be, and what helps. |
| `Heat` | `PanelHeat?` | Set a new one after a change. |
| `Measured` | `double` | What a sensor in the panel shows, in °C, to compare with the estimate. NaN, the default, for none. Default: `NaN`. |
| `Units` | `ChartUnits` | Default: `Metric`. |


## UiParetoChart

`class UiParetoChart : UiChart`

What matters most: columns from the largest to the smallest, and a line that adds them up to 100 %. The columns and the line have the same scale. The few that make most of it have the strong color.

| Property | Type | About |
|---|---|---|
| `Analysis` | `ParetoAnalysis` |  |
| `Description` | `string` |  |
| `Items` | `IEnumerable<ParetoItem>?` | In any order. Set a new list to show new values. |
| `MarkedShare` | `double` | The columns that make this share together have the strong color. 0.8 to begin with, 0 for none. Default: `0.8`. |
| `MaximumColumns` | `int` | With more things than this, the last column is the sum of the smallest. Default: `10`. |
| `SelectedName` | `string?` | What the user clicked, such as to filter a table by it. A click on the same column takes it back. The sum of the smallest cannot be selected. |


## UiPhasorDiagram

`class UiPhasorDiagram : UiChart`

Voltages and currents as arrows, such as those of three phases. The currents are the arrows with a dashed line and have a scale of their own.

| Property | Type | About |
|---|---|---|
| `CurrentMaximum` | `double` | The current at the outer circle. NaN, the default, gives the largest one three quarters of it. Default: `NaN`. |
| `CurrentUnit` | `string` | Default: `"A"`. |
| `Description` | `string` |  |
| `Order` | `PhaseOrder` | The order of the voltages. Unknown unless there are three. |
| `Phasors` | `ObservableCollection<Phasor>` | The first voltage and the first current belong together, and so on. They get the same color. |
| `VoltageMaximum` | `double` | The voltage at the outer circle. NaN, the default, fits it to the largest one. Default: `NaN`. |
| `VoltageUnit` | `string` | Default: `"V"`. |


## UiPieChart

`class UiPieChart : UiChart`

Parts of a whole, as slices of a pie or a ring, with their names and shares beside it. For more than about six parts, a `UiBarChart` is easier to read.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Hole` | `double` | Part of the radius that is empty, from 0 for a pie to 0.9. A ring such as 0.6 has the total in its middle. Default: `0`. |
| `Items` | `ObservableCollection<BarItem>` | The parts, clockwise from the top. Only values above zero have a slice. |
| `MaximumSlices` | `int` | With more parts than this, the smallest ones become one slice with the name "Other". Default: `8`. |
| `ShowLegend` | `bool` | Has the names and shares beside the pie. Default: `True`. |


## UiPositionIndicator

`class UiPositionIndicator : UiInstrument`

A control valve or damper with the position it is told to take and the one it has, in percent open. It says so when the two stay apart.

| Property | Type | About |
|---|---|---|
| `Command` | `double` | The position asked for, in percent open. NaN when it is not known. Default: `NaN`. |
| `Description` | `string` |  |
| `Kind` | `ActuatorKind` | Default: `Valve`. |
| `Position` | `double` | The position measured, in percent open. NaN has no signal. Default: `NaN`. |
| `ResponseTime` | `TimeSpan` | How long it may stand still away from the command, 30 seconds to begin with. Default: `00:00:30`. |
| `State` | `PositionState` | Default: `Unknown`. |
| `Tolerance` | `double` | A difference up to this, in percent, is in place. Default: `3`. |

| Event | About |
|---|---|
| `StateChanged` |  |


## UiPowerMeter

`class UiPowerMeter : UiInstrument`

The face of a power meter: the power of all phases, a table of the phases, and what is not as it should be.

| Property | Type | About |
|---|---|---|
| `Demand` | `PowerDemand?` | The mean of each quarter of an hour. Null leaves it out. |
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is not as it should be, the worst first. |
| `Limits` | `PowerLimits?` | What the readings are compared with. Null judges nothing. |
| `Readings` | `PowerReadings?` |  |


## UiPressureEnthalpyDiagram

`class UiPressureEnthalpyDiagram : UiChart`

The pressure-enthalpy diagram of a refrigerant, with a refrigeration cycle on it. Pressures are absolute.

| Property | Type | About |
|---|---|---|
| `Cycle` | `RefrigerationCycle?` | Drawn when it is valid and of the same refrigerant. |
| `Description` | `string` |  |
| `EnthalpyMaximum` | `double` | Default: `NaN`. |
| `EnthalpyMinimum` | `double` | Left end of the axis. NaN, the default, fits it. The ends of the pressure are `UiChart.Minimum` and `UiChart.Maximum`. Default: `NaN`. |
| `Refrigerant` | `Refrigerant?` | Its name in XAML, such as "R744". Null takes that of the cycle. |
| `ShowEntropy` | `bool` | The lines of equal entropy, along which a compression without losses goes. Default: `True`. |
| `Units` | `ChartUnits` | What the chart shows. The values, and the ends of the axes, are in bar and kJ/kg all the same. Default: `Metric`. |


## UiPsychrometricChart

`class UiPsychrometricChart : UiChart`

The psychrometric chart: temperature and water in the air, with the way of the air through coolers, heaters and rooms.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `IsConnected` | `bool` | Draws arrows from each point to the next one. Default: `True`. |
| `Points` | `ObservableCollection<AirPoint>` | In the order in which the air passes them. Give them the pressure of the chart. |
| `Pressure` | `double` | The absolute pressure for which the curves are, in bar. See `MoistAir.PressureAt` for places high above the sea. Default: `1.01325`. |
| `ShowEnthalpy` | `bool` | The lines of equal enthalpy. Default: `True`. |
| `TemperatureMaximum` | `double` | NaN, the default, is 45 °C or more. Default: `NaN`. |
| `TemperatureMinimum` | `double` | Left end of the axis, in °C. NaN, the default, is -10 or less. The ends of the water are `UiChart.Minimum` and `UiChart.Maximum`. Default: `NaN`. |
| `Units` | `ChartUnits` | What the chart shows. The values, and the ends of the axes, are in °C and g/kg all the same. Default: `Metric`. |


## UiPumpCurve

`class UiPumpCurve : UiChart`

The curve of a pump and of its pipes, and where the pump works now: from a measured flow, or else where the curves meet. It says when the pump works far from its best flow, has too little NPSH, or gives less head than its curve.

| Property | Type | About |
|---|---|---|
| `CurrentCurve` | `PumpCurve?` | The curve at the speed now, or null when the pump stands still or has no signal. |
| `Description` | `string` |  |
| `Detail` | `PumpDetail` | What the small chart below shows. It needs room, and points that have it. Default: `Efficiency`. |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is worth a look. Empty when all is well, or not enough is known. |
| `Flow` | `double` | As measured. NaN without a flow meter: then the pump is where its curve meets `UiPumpCurve.Pipes`. Default: `NaN`. |
| `FlowUnit` | `string?` | Default: `"m³/h"`. |
| `Head` | `double` | As measured. NaN takes it from the curve. Default: `NaN`. |
| `HeadTolerance` | `double` | How far the measured head may be from the curve, as a part of it. 0.1 to begin with. Default: `0.1`. |
| `NpshAvailable` | `double` | The NPSH that the plant offers, in the unit of the head. NaN when it is not known. Default: `NaN`. |
| `OtherSpeeds` | `IEnumerable<double>?` | Speeds with a thin curve of their own, such as 0.6 and 0.8. |
| `Pipes` | `SystemCurve?` | The pipes. Null when they are not known. |
| `PowerUnit` | `string?` | Default: `"kW"`. |
| `PreferredFrom` | `double` | The preferred flows begin here, as a part of the best flow. The maker of the pump knows the right one. Default: `0.7`. |
| `PreferredTo` | `double` | Default: `1.2`. |
| `Pump` | `PumpCurve?` | At its full speed. |
| `Speed` | `double` | The speed now. 1 is the speed of `UiPumpCurve.Pump`, 0 a pump that stands still, and NaN no signal. Default: `1`. |
| `WorkingPoint` | `PumpPoint?` | Where the pump works now, or null when that is not known. |

| Event | About |
|---|---|
| `Updated` | After `UiPumpCurve.WorkingPoint` or `UiPumpCurve.Findings` were worked out again. |


## UiPushButton

`class UiPushButton : UiOperatorControl`

A round push button with a lamp. The lamp shows what the machine reports, not what was pushed. Never use it for an emergency stop.

| Property | Type | About |
|---|---|---|
| `Action` | `PushButtonAction` | Default: `Momentary`. |
| `Description` | `string` |  |
| `IsConfirmed` | `bool?` | What the machine reports: true when it does what this button asks for. Null when it does not say. |
| `IsOn` | `bool` | True while the button asks. Bind it to the command of the machine. |
| `TextOnButton` | `string?` | Short, such as "Start" or "I". |
| `Tone` | `Tone` | The color of the lamp. Default: `Success`. |


## UiRadialGauge

`class UiRadialGauge : UiGauge`

Dial over three quarters of a circle, with ranges, ticks and an optional setpoint.


## UiReadout

`class UiReadout : UiGauge`

One large number with its unit and state.


## UiRefrigerantLog

`class UiRefrigerantLog : UiChart`

The leak rates of a `RefrigerantLog` against their limit, the work that was done, and what is due.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` | What is due, and what has to be reported. |
| `Log` | `RefrigerantLog?` |  |
| `Today` | `DateOnly?` | The day to compare with what is due. Null, the default, is today. A page that stays open over midnight has to set it. |
| `Units` | `ChartUnits` | Default: `Metric`. |


## UiRegisterViewer

`class UiRegisterViewer : UiInstrument`

Raw Modbus registers, and what they mean in every type and byte order. For the start-up of a device whose manual leaves that open: enter what its display shows as `UiRegisterViewer.Expected`, and the ways that fit are marked.

The up and down arrows choose a register, left and right a way to read it, and Ctrl+C copies its address for a file of points.

| Property | Type | About |
|---|---|---|
| `Block` | `RegisterBlock?` | What to show. After a new reading of the same registers, those that changed are marked. |
| `Description` | `string` |  |
| `Expected` | `double` | A value that must be in there somewhere, such as the one on the display of the device. NaN, the default, looks for none. Default: `NaN`. |
| `Matches` | `IReadOnlyList<RegisterMatch>` | The ways to read the registers that give `UiRegisterViewer.Expected`, the likeliest first. |
| `SelectedAddress` | `ModbusAddress?` | The register that is chosen, and the way it is read. Its `ModbusAddress.ToText` is the address for a file of points. |
| `Tolerance` | `double` | How far off `UiRegisterViewer.Expected` may be. 0.05 by default. Default: `0.05`. |

| Event | About |
|---|---|
| `Updated` | After `UiRegisterViewer.SelectedAddress` or `UiRegisterViewer.Matches` changed. |


## UiRunCounter

`class UiRunCounter : UiInstrument`

How long a machine has run and how often it started, with the time left until its next service. It shows what it is told, and counts nothing itself.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Hours` | `double` | The running hours. NaN has no signal. Default: `NaN`. |
| `HoursLeft` | `double` | The hours until the next service, below zero when it is overdue. NaN without a signal or an interval. |
| `LastService` | `double` | The running hours at the last service. NaN, the default, is 0. Default: `NaN`. |
| `ServiceInterval` | `double` | The running hours from one service to the next. NaN, the default, shows no service. Default: `NaN`. |
| `ServiceText` | `string` | Such as "Service in 320 h", "Service due" or "Service overdue by 40 h". Empty without an interval. |
| `Starts` | `double` | NaN, the default, leaves the starts out. Default: `NaN`. |
| `Tone` | `Tone` |  |
| `WarnBefore` | `double` | With how many hours left it warns. NaN, the default, is a tenth of the interval. Default: `NaN`. |


## UiScope

`class UiScope : UiInstrument`

Oscilloscope for up to four fast signals: ten divisions wide and eight high, with a trigger and two cursors.

| Property | Type | About |
|---|---|---|
| `Channels` | `ObservableCollection<ScopeChannel>` |  |
| `CursorA` | `double` | In seconds from the trigger. Default: `-0.001`. |
| `CursorB` | `double` | Default: `0.001`. |
| `Description` | `string` |  |
| `DisplayBrush` | `Brush?` | Default: `#FF000000`. |
| `IsRunning` | `bool` | False keeps the picture. The time per division can still be changed, as far as the channels have the samples. Default: `True`. |
| `ShowCursors` | `bool` |  |
| `State` | `ScopeState` |  |
| `TimePerDivision` | `double` | In seconds. The screen has ten divisions. Default: `0.001`. |
| `TriggerChannel` | `ScopeChannel?` | The channel whose signal starts the picture. Null for the first. |
| `TriggerLevel` | `double` | In the unit of the channel. Default: `0`. |
| `TriggerMode` | `TriggerMode` | Default: `Auto`. |
| `TriggerPlace` | `double` | Where the trigger is on the screen, from 0 at the left to 1. Default: `0.5`. |
| `TriggerSlope` | `TriggerSlope` | Default: `Rising`. |

| Constant or field | About |
|---|---|
| `MaxChannels` | Value: `4`. |


## UiSelectorSwitch

`class UiSelectorSwitch : UiOperatorControl`

A turning switch with two to five positions, such as Hand, Off and Auto.

| Property | Type | About |
|---|---|---|
| `ConfirmedPosition` | `int?` | The position in which the machine says it is. Null when it does not say. |
| `Description` | `string` |  |
| `Position` | `int` | The position asked for, from 0. Default: `0`. |
| `Positions` | `ObservableCollection<string>` | Their names, from left to right. |

| Constant or field | About |
|---|---|
| `MaxPositions` | Value: `5`. |


## UiSetpointProgram

`class UiSetpointProgram : UiChart`

A `SetpointProgram` as a line over time, with the place where it is now and the measured value. Give it a `UiSetpointProgram.Run`, or `UiSetpointProgram.Program` and `UiSetpointProgram.Elapsed` when a controller goes through the program.

| Property | Type | About |
|---|---|---|
| `Actual` | `double` | The measured value. NaN for none. Default: `NaN`. |
| `Description` | `string` |  |
| `Elapsed` | `TimeSpan?` | The place in the program, such as from the controller. Null when it does not run. |
| `Program` | `SetpointProgram?` |  |
| `Run` | `ProgramRun?` | The program that this computer goes through. It counts before the other three. |


## UiSetpointScale

`class UiSetpointScale : UiLinearGauge`

A straight gauge on which the setpoint and two limits can be dragged. A drag gives one new value, when the mouse is let go; Escape gives none.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `HighLimit` | `double` | The value should not go above this. The setpoint cannot. NaN for none. Default: `NaN`. |
| `IsReadOnly` | `bool` | True shows the setpoint and the limits, but nobody can change them. |
| `LowLimit` | `double` | The value should not go below this. The setpoint cannot. NaN for none. Default: `NaN`. |
| `Step` | `double` | What a drag rounds to and an arrow key adds. Default: `1`. |


## UiSignalConverter

`class UiSignalConverter : Control`

Converts between an electrical signal and what it means: type the current, voltage or resistance, the value, the percent, or the number of the analog input, and the others follow. For commissioning, next to a multimeter.

| Property | Type | About |
|---|---|---|
| `IsReadOnly` | `bool` | For a signal that the app measures. |
| `Label` | `string?` |  |
| `Reading` | `SignalReading` |  |
| `Scale` | `SignalScale?` | The range that the user sets for a linear signal is in here too. |
| `Scales` | `IReadOnlyList<SignalScale>` | What the user can choose from. `UiSignalConverter.Usual` to begin with. With only one the choice is not shown. |
| `Signal` | `double` | In the unit of the signal. NaN, the default, for none. All other numbers follow from it. Default: `NaN`. |
| `StateText` | `string` |  |
| `StateTone` | `Tone` | Default: `Neutral`. |
| `Usual` (static) | `IReadOnlyList<SignalScale>` | Common signals and sensors, with 0 to 100 % where the range is open. |


## UiSignalMeter

`class UiSignalMeter : UiGauge`

A needle meter for the strength of a received signal in dBm. The scale has S1 to S9 in steps of 6 dB, then up to 60 dB over S9 closer together. The part over S9 is red.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Peak` | `double` | The strongest level of the last moments, or NaN. |
| `PeakTime` | `TimeSpan` | How long the strongest level stays marked. Zero for no mark. Default: `00:00:02`. |
| `S9Level` | `double` | The level of S9 in dBm: by convention -73 below 30 MHz and -93 above. The scale follows it. Default: `-73`. |
| `SignalText` | `string` | The value as amateurs say it, such as S7 or S9+20. |

| Method | About |
|---|---|
| `void ResetPeak()` |  |


## UiSparkline

`class UiSparkline : UiInstrument`

A small chart without axes, for a table row or beside a number. It shows how a value moved, not how high it is.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Format` | `string` | Number format in the tooltip and for screen readers. Default: `"0.##"`. |
| `Kind` | `SparklineKind` | A line for something measured all the time, or columns for amounts per day or month. Columns start at zero. Default: `Line`. |
| `Maximum` | `double` | The value at the upper edge. NaN, the default, fits it to the data. Default: `NaN`. |
| `Minimum` | `double` | The value at the lower edge. NaN, the default, fits it to the data. Set both ends to compare several sparklines. Default: `NaN`. |
| `NormalFrom` | `double` | Start of the normal range, drawn as a band. NaN means no lower end. Default: `NaN`. |
| `NormalTo` | `double` | End of the normal range. NaN means no upper end. Default: `NaN`. |
| `ShowExtremes` | `bool` | Marks the lowest and the highest value of a line. |
| `ShowLast` | `bool` | Marks the latest value. Default: `True`. |
| `Unit` | `string?` | Unit in the tooltip and for screen readers. |
| `Values` | `IEnumerable?` | The numbers, oldest first: any list of numbers, or a `TrendSeries`. An empty value or NaN is a gap. Changes of an `ObservableCollection` or a series show at once. |


## UiSpectrum

`class UiSpectrum : UiSpectrumBase`

Live spectrum of a receiver: the level at each frequency, with an average, held peaks, markers and the filter. Click or drag the filter to tune, drag elsewhere to move the range, and zoom with Ctrl+wheel.

| Property | Type | About |
|---|---|---|
| `Averaging` | `int` | Over how many sweeps the line is averaged. 1 shows each as it comes. Default: `1`. |
| `HoldPeak` | `bool` | Adds a line at the strongest level since the last `UiSpectrum.ResetPeak`. |
| `Markers` | `FreezableCollection<SpectrumMarker>` |  |
| `Unit` | `string?` | Default: `"dBm"`. |

| Method | About |
|---|---|
| `void ResetPeak()` |  |


## UiSpectrumBase

`abstract class UiSpectrumBase : UiInstrument`

Base of the spectrum and the waterfall: frequencies from left to right, the filter at the tuned frequency, and tuning with mouse and keys.

| Property | Type | About |
|---|---|---|
| `Band` | `SpectrumBand?` | The range, the tuning and the sweeps. Give a spectrum and a waterfall the same one. |
| `Description` | `string` |  |
| `DisplayBrush` | `Brush?` | Behind the signal. Default: `#FF000000`. |
| `Maximum` | `double` | The strongest level shown. Default: `-30`. |
| `Minimum` | `double` | The weakest level shown, in the unit of the sweeps. Default: `-130`. |


## UiStateTimeline

`class UiStateTimeline : UiTimeChart`

When each motor or valve was in which state, as bars over time, one line for each.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `States` | `FreezableCollection<TimelineState>` | Off, On and Fault to begin with. A state that is not in the list is shown like On. |
| `Tracks` | `ObservableCollection<StateTrack>` |  |


## UiStraightGauge

`abstract class UiStraightGauge : UiGauge`

Base of the straight instruments: label, value and state around a horizontal or vertical scale.

| Property | Type | About |
|---|---|---|
| `Orientation` | `Orientation` | Default: `Horizontal`. |


## UiTankGauge

`class UiTankGauge : UiStraightGauge`

Vessel filled to the value, for levels.


## UiTemperatureRecord

`class UiTemperatureRecord : UiInstrument`

A month of a `TemperatureRecord`: a row for each day with its line over 24 hours, the lowest and highest temperature, the time outside the limits, and who signed it. Up and Down choose a day, Page Up and Page Down another month.

| Property | Type | About |
|---|---|---|
| `Days` | `IReadOnlyList<RecordDay>` | The days on show, up to the newest reading. |
| `Description` | `string` |  |
| `Month` | `DateOnly?` | Any day of the month to show. Null, the default, is the month of the newest reading. |
| `Record` | `TemperatureRecord?` |  |
| `SelectedDay` | `DateOnly?` | The day that was clicked. Null for none. It may be in another month than the one on show. |
| `ShownMonth` | `DateOnly` | The first day of the month on show. |
| `Summary` | `string` | One line, such as "2 days outside the limits, 3 not signed". |
| `Units` | `ChartUnits` | Default: `Metric`. |

| Method | About |
|---|---|
| `void Turn(int months)` | Shows the month before or after, as far as there are readings. |


## UiThermalLoad

`class UiThermalLoad : UiChart`

How warm a motor is by a `MotorThermalModel`: the time that was, and where it goes at the current now.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` |  |
| `Future` | `TimeSpan` | How far to look ahead. A quarter of an hour to begin with. Default: `00:15:00`. |
| `Model` | `MotorThermalModel?` |  |
| `Past` | `TimeSpan` | How much of the time before now to show. Half an hour to begin with. Default: `00:30:00`. |


## UiTimeChart

`abstract class UiTimeChart : UiChart`

Base of the charts over time. The user zooms with Ctrl and the mouse wheel or + and -, and looks back by dragging, with Page Up and Page Down. End follows the newest reading again, and a double-click goes back to how it was.

| Property | Type | About |
|---|---|---|
| `AllowZoom` | `bool` | Whether the user can zoom and look back. Default: `True`. |
| `Span` | `TimeSpan` | How long a time to show, up to the newest reading. Zero, the default, shows everything. Zooming changes it. Default: `00:00:00`. |
| `TimeView` | `ChartTimeView?` | Shows the same time as the other charts with this view. It goes before `UiTimeChart.Span` and `UiTimeChart.ViewTime`. |
| `ViewTime` | `DateTime?` | The newest time to show, to look back. Null, the default, follows the newest reading. |

| Method | About |
|---|---|
| `void ResetZoom()` | Goes back to the span before the user zoomed, and to the newest reading. |
| `void ShowLive()` | Follows the newest reading. |
| `void ShowNext()` | Shows the time after this one, up to the newest reading. |
| `void ShowPrevious()` | Shows the time before this one, down to the oldest reading. |
| `void Zoom(double factor)` | Shows less time for a factor below 1, and more for one above. A chart that follows the newest reading goes on doing so. |


## UiTreemap

`class UiTreemap : UiChart`

Parts of a whole as rectangles, for more of them than a pie can show, and for parts within parts, such as the cost of the devices in each panel. The area is the value.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Items` | `ObservableCollection<TreemapItem>` | The parts of the first level. When they have parts of their own, each of them has a color. |


## UiTrendChart

`class UiTrendChart : UiTimeChart`

Lines over time, for live or recorded values that share one unit. Up to eight series.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Series` | `ObservableCollection<TrendSeries>` |  |

| Constant or field | About |
|---|---|
| `MaxSeries` | Value: `8`. |


## UiTripCurveChart

`class UiTripCurveChart : UiChart`

When breakers and fuses trip, on logarithmic scales of current and time, with the currents of the loads they protect. It shows the curves it is given and decides nothing: whether a device suits is for its data sheet and the one who designs the panel.

| Property | Type | About |
|---|---|---|
| `CurrentMaximum` | `double` | Default: `NaN`. |
| `CurrentMinimum` | `double` | Left end of the axis, in amperes. NaN, the default, fits it. The ends of the time are `UiChart.Minimum` and `UiChart.Maximum`, in seconds. Default: `NaN`. |
| `Curves` | `ObservableCollection<TripCurve>` |  |
| `Description` | `string` |  |
| `FaultCurrent` | `double` | A line up at the current of a short circuit, in amperes. NaN for none. Default: `NaN`. |
| `FaultName` | `string` | Default: `"Short circuit"`. |
| `Loads` | `ObservableCollection<LoadCurve>` | Drawn as dashed lines. |

| Constant or field | About |
|---|---|
| `MaxCurves` | Value: `8`. |


## UiVibrationTrend

`class UiVibrationTrend : UiChart`

The values of a `VibrationTrend` over the zones from good to damage, with the repairs, and where the vibration goes.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `Findings` | `IReadOnlyList<InstrumentFinding>` |  |
| `Trend` | `VibrationTrend?` |  |
| `Units` | `ChartUnits` | mm/s, or in/s. Both are effective values (RMS). Default: `Metric`. |


## UiWaterfall

`class UiWaterfall : UiSpectrumBase`

The sweeps of a receiver as lines of color, the newest at the top. Below a `UiSpectrum` of the same width the frequencies line up.

| Property | Type | About |
|---|---|---|
| `Colors` | `ColorScale` | Default: `Heat`. |
| `History` | `int` | How many sweeps are kept, to draw them again after zooming or moving. Each takes one line of the screen and 4 bytes per level. Default: `2000`. |

| Method | About |
|---|---|
| `void Clear()` |  |


## UiWeekSchedule

`class UiWeekSchedule : UiInstrument`

A week with a row for each day and the times at which something is on, or has a value of its own. The user drags the times or changes them with the keyboard. Rows below the week are for exceptions.

| Property | Type | About |
|---|---|---|
| `CanRedo` | `bool` |  |
| `CanUndo` | `bool` |  |
| `CopyToWeekCommand` (static) | `RoutedUICommand` | Gives every day of the week the periods of the selected day. |
| `Description` | `string` |  |
| `Format` | `string` | Default: `"0.#"`. |
| `HasValues` | `bool` | True for periods with a number, such as a setpoint. False for on and off. |
| `InsertCommand` (static) | `RoutedUICommand` | Adds a period to the selected day. |
| `IsReadOnly` | `bool` |  |
| `NewValue` | `double` | The value of a period that the user adds. Default: `1`. |
| `Now` | `DateTime?` | A mark at this moment, which the app moves on. Null for none. |
| `OffText` | `string` | What the time between the periods means, such as "Normal, 5 °C". Default: `"Off"`. |
| `OnText` | `string` | What a period means without values, such as "Defrost". Default: `"On"`. |
| `Schedule` | `WeekSchedule?` |  |
| `SelectedDay` | `ScheduleDay?` | The day or exception in which the user works. |
| `SelectedPeriod` | `SchedulePeriod?` |  |
| `SelectedValue` | `double` | The value of the selected period, for a field beside the schedule. NaN when none is selected. Default: `NaN`. |
| `TimeStep` | `TimeSpan` | What a drag rounds to and an arrow key adds. Default: `00:15:00`. |
| `Unit` | `string?` |  |
| `ValueStep` | `double` | What + and - add to a value. Default: `0.5`. |

| Method | About |
|---|---|
| `void CopyDay()` | Keeps the periods of the selected day for `UiWeekSchedule.PasteDay`. |
| `void CopyToWeek()` | Gives every day of the week the periods of the selected day. Exceptions stay. Each day is a step of its own for undo. |
| `void Delete()` | Deletes the selected period. |
| `void Insert()` | Adds a period of an hour, or less where there is less room: after the selected one, or else from 8:00. |
| `void PasteDay()` | Gives the selected day the periods of the copied one. |
| `void Redo()` |  |
| `void Select(ScheduleDay day, SchedulePeriod? period = null)` | Selects a period of a day, or with null the day alone. |
| `void Undo()` |  |

| Event | About |
|---|---|
| `Edited` | After the user changed the schedule. `WeekSchedule.Changed` comes after changes in code too. |
| `SelectionChanged` | After the user or `UiWeekSchedule.Select` chose another day or period. |


## UiXYChart

`class UiXYChart : UiChart`

One value against another, such as the head of a pump over its flow, with the point where it works now.

| Property | Type | About |
|---|---|---|
| `Description` | `string` |  |
| `IsLogarithmic` | `bool` | Equal distances from bottom to top are equal factors. Points that are not above zero have no place then, and are left out. |
| `Mark` | `Point?` | A marked point, such as where the pump works now. Null for none. |
| `MarkName` | `string` | Default: `"Now"`. |
| `Series` | `ObservableCollection<XYSeries>` |  |
| `XFormat` | `string` | Default: `"0.##"`. |
| `XIsLogarithmic` | `bool` | The same from left to right. |
| `XLabel` | `string?` | What goes from left to right, such as "Flow". |
| `XMaximum` | `double` | Default: `NaN`. |
| `XMinimum` | `double` | Left end of the axis. NaN, the default, fits it to the data. Default: `NaN`. |
| `XUnit` | `string?` |  |

| Constant or field | About |
|---|---|
| `MaxSeries` | Value: `8`. |


## VibrationTrend

`sealed class VibrationTrend`

The vibration of a bearing over weeks and months. It says in which zone it is, how much it changed since the machine was new or repaired, and when it will reach the next zone if it goes on like this. Use it from one thread.

| Constructor | About |
|---|---|
| `VibrationTrend(string name, VibrationZones zones)` |  |

| Property | Type | About |
|---|---|---|
| `Baseline` | `double` | The value in mm/s when it was new or repaired: the middle one of the first five since then. NaN without at least five. |
| `Horizon` | `TimeSpan` | A forecast goes no further than this. Half a year to begin with. |
| `Line` | `(double, double)?` | The straight line through the values of the `VibrationTrend.Window`: its value at the last time, and how much it goes up each day. Null with less than six values, or when they are spread too much to tell a direction. |
| `Name` | `string` |  |
| `Repairs` | `IReadOnlyList<(DateTime, string)>` | After each of these the trend begins anew. |
| `Values` | `IReadOnlyList<TrendPoint>` | The values in mm/s, the oldest first. |
| `Window` | `TimeSpan` | How far back to look for the direction. Sixty days to begin with. |
| `Zones` | `VibrationZones` |  |

| Method | About |
|---|---|
| `void Add(DateTime time, double value)` | Adds a value in mm/s. NaN is left out. Take them at the same speed and load, or they cannot be compared. |
| `void AddRange(IEnumerable<TrendPoint> values)` |  |
| `void AddRepair(DateTime time, string text)` | Notes a repair, such as "New bearing". What was before it does not count for the trend. |
| `IReadOnlyList<InstrumentFinding> Check(ChartUnits units = Metric)` | What a person should know, with the worst first. Empty when all is well. |
| `DateTime? Reaches(double value)` | When the line gets to a value in mm/s. Null when it is there already, does not go up, or needs longer than the `VibrationTrend.Horizon`. |

| Event | About |
|---|---|
| `Changed` |  |


## VibrationZones

`sealed record VibrationZones`

Where a vibration is good or bad. The ends of the zones are in mm/s, as the effective value (RMS) of the speed.

| Constructor | About |
|---|---|
| `VibrationZones(double Good, double Acceptable, double Poor)` | Where a vibration is good or bad. The ends of the zones are in mm/s, as the effective value (RMS) of the speed. |

| Property | Type | About |
|---|---|---|
| `Acceptable` | `double` | Up to here it can run for as long as wanted: zone B. |
| `Good` | `double` | Up to here it is like new: zone A. |
| `Poor` | `double` | Up to here it can run for a while, until it is repaired: zone C. Above it, in zone D, it is damaged. |

| Method | About |
|---|---|
| `VibrationZones Of(MachineSize size, bool isFlexible)` (static) | The usual zones for industrial machines, known from ISO 10816-3 and ISO 20816-3. They are for motors, fans and the like with turning parts, and not for piston compressors. What the maker says goes first. |
| `Char ZoneOf(double value)` | A, B, C or D. |


## WeekSchedule

`sealed class WeekSchedule`

What is wanted at each time of a week, with exceptions for some dates. Times are those of the wall clock. It switches nothing: the app or the controller asks it.

| Property | Type | About |
|---|---|---|
| `Exceptions` | `ObservableCollection<ScheduleException>` | Where two are for the same date, the later one in the list counts. |
| `Item` | `ScheduleDay` |  |

| Method | About |
|---|---|
| `ScheduleDay DayFor(DateTime date)` | The exception or the day of the week that counts on a date. |
| `DateTime? NextChange(DateTime after)` | When something else is wanted next, or null when nothing changes within a year. |
| `SchedulePeriod? PeriodAt(DateTime time)` | The period at a moment, or null when it is off. |
| `void Set(IEnumerable<DayOfWeek> days, params IEnumerable<SchedulePeriod> periods)` | Gives several days the same periods. |

| Event | About |
|---|---|
| `Changed` | After any change of a day or an exception. |


## XYSeries

`sealed class XYSeries`

A curve or a group of points of a `UiXYChart`, in the order given. It keeps the newest `XYSeries.Capacity` points. Use it on the UI thread.

| Constructor | About |
|---|---|
| `XYSeries(string name, IEnumerable<Point>? points = null, int capacity = 10000)` |  |

| Property | Type | About |
|---|---|---|
| `Capacity` | `int` |  |
| `ColorSlot` | `int?` | Color slot, 0 to 7. Left out, it is the place in the chart. |
| `Name` | `string` |  |
| `Points` | `IReadOnlyList<Point>` | NaN is a gap in the line. |
| `Style` | `XYStyle` |  |

| Method | About |
|---|---|
| `void Add(double x, double y)` |  |
| `void AddRange(IEnumerable<Point> points)` |  |
| `void Clear()` |  |

| Event | About |
|---|---|
| `Changed` |  |


## XYStyle

`enum XYStyle`

| Value | About |
|---|---|
| `Line` |  |
| `Points` |  |
| `LineAndPoints` |  |


## ZoneLimit

`sealed class ZoneLimit`

One limitation inside a zone, such as "Speed", "30 to 60 Hz". Zones that use the same names line up in the table.

| Constructor | About |
|---|---|
| `ZoneLimit(string name, string text)` |  |

| Property | Type | About |
|---|---|---|
| `Name` | `string` |  |
| `Text` | `string` |  |

