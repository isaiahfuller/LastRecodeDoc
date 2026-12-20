using System.ComponentModel;
using LastRecodeDoc.Template.Configuration;

namespace LastRecodeDoc.Configuration;

public class Config : Configurable<Config>
{
    [DisplayName("Inventory poll interval (ms)")]
    [Description("Time between Volume 1 inventory reads. Range: 50–5000 milliseconds.")]
    [DefaultValue(250)]
    public int PollIntervalMs { get; set; } = 250;
}

public class ConfiguratorMixin : ConfiguratorMixinBase { }
