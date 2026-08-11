namespace Jenkins.Domain.Adoption;

/// <summary>
/// The declared intent for a repo's strangler-fig migration onto the control plane —
/// the operator's <em>planned</em> position on the ladder, distinct from the
/// <em>derived</em> stage a repo has actually reached (which the web-admin board computes
/// live from builds/services/mappings). Ordered from "we intend to onboard it" to
/// "fully carved off and running autonomously".
/// </summary>
public enum AdoptionPhase
{
    /// <summary>Identified for migration; no CI wired yet.</summary>
    Planned = 0,

    /// <summary>Building on the control plane's CI, but not deploying through it.</summary>
    CiOnly = 1,

    /// <summary>Deploying to a dev/test environment via the control plane.</summary>
    DevTest = 2,

    /// <summary>Promoting through environments (staging → prod behind gates).</summary>
    Promotion = 3,

    /// <summary>Serving production traffic through the control plane.</summary>
    Production = 4,

    /// <summary>Auto-deploy + previews on; the pipeline runs without hand-holding.</summary>
    Autonomous = 5,

    /// <summary>Fully carved off from the monolith into its own deployable component(s).</summary>
    Modularized = 6,
}
