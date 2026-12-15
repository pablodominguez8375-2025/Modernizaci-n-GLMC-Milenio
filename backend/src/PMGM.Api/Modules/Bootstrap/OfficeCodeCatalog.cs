namespace PMGM.Api.Modules.Bootstrap;

/// <summary>
/// Catálogo canónico de códigos institucionales de cargos. Los alias ingleses se
/// mantienen únicamente para leer cargas y datos históricos durante la transición.
/// Los nuevos registros deben persistir siempre el código canónico en español.
/// </summary>
public static class OfficeCodeCatalog
{
    private static readonly IReadOnlyDictionary<string, string> Aliases =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["worshipful_master"] = "venerable_maestro",
            ["venerable_master"] = "venerable_maestro",
            ["immediate_past_master"] = "inmediato_ex_venerable_maestro",
            ["first_warden"] = "primer_vigilante",
            ["second_warden"] = "segundo_vigilante",
            ["orator"] = "orador",
            ["secretary"] = "secretario",
            ["hospitalaria"] = "hospitalario",
            ["treasurer"] = "tesorero",
            ["first_deacon"] = "primer_diacono",
            ["second_deacon"] = "segundo_diacono",
            ["master_of_ceremonies"] = "maestro_de_ceremonias",
            ["inner_guard"] = "guarda_templo_interno",
            ["outer_guard"] = "guarda_templo_externo",
            ["master_of_harmony"] = "maestro_de_armonia",
            ["treasurer_deputy"] = "tesorero_adjunto",
            ["secretary_deputy"] = "secretario_adjunto",
            ["hospitalaria_deputy"] = "hospitalario_adjunto",
            ["grand_master"] = "gran_maestro",
            ["immediate_past_grand_master"] = "inmediato_ex_gran_maestro",
            ["grand_first_warden"] = "gran_primer_vigilante",
            ["grand_second_warden"] = "gran_segundo_vigilante",
            ["grand_orator"] = "gran_orador",
            ["grand_secretary"] = "gran_secretario",
            ["grand_secretary_deputy"] = "gran_secretario_adjunto",
            ["grand_treasurer"] = "gran_tesorero",
            ["grand_treasurer_deputy"] = "gran_tesorero_adjunto",
            ["grand_hospitalaria"] = "gran_hospitalario",
            ["grand_hospitalaria_deputy"] = "gran_hospitalario_adjunto",
            ["grand_archivist"] = "gran_archivero",
            ["grand_master_of_ceremonies"] = "gran_maestro_de_ceremonias",
            ["grand_master_of_ceremonies_deputy"] = "gran_maestro_de_ceremonias_adjunto",
            ["grand_first_deacon"] = "gran_primer_diacono",
            ["grand_second_deacon"] = "gran_segundo_diacono",
            ["grand_inner_guard"] = "gran_guarda_templo_interno",
            ["grand_outer_guard"] = "gran_guarda_templo_externo",
            ["grand_master_of_harmony"] = "gran_maestro_de_armonia",
            ["internal_affairs"] = "regimen_interior",
            ["instruction_department_head"] = "jefatura_departamento_docencia",
            ["action_department_head"] = "jefatura_departamento_accion",
            ["publications_department_head"] = "jefatura_departamento_publicaciones",
            ["grand_chancellor"] = "gran_canciller",
            ["public_relations_department_head"] = "jefatura_departamento_relaciones_publicas",
            ["legal_department_head"] = "jefatura_departamento_juridico",
            ["regional_delegate"] = "delegado_regional"
        };

    public static string Canonicalize(string code)
        => Aliases.TryGetValue(code.Trim(), out var canonical) ? canonical : code.Trim().ToLowerInvariant();

    public static IReadOnlyCollection<string> AcceptedCodes(string canonical)
        => Aliases.Where(x => x.Value.Equals(canonical, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Key).Append(canonical).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static IReadOnlyDictionary<string, string> AllAliases => Aliases;
}
