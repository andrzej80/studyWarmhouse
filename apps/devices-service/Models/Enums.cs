namespace DevicesService.Models;

public enum DeviceStatus { Pending, Online, Offline }

public enum CapabilityKind { Control, Measure }

public enum CommandSource { User, Scenario }

public enum CommandStatus { Requested, Completed, Failed }
