// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Medical.Components;
using Content.Shared.Actions;
using Content.Shared.CartridgeLoader;
using Content.Shared.CartridgeLoader.Cartridges;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Verbs;

namespace Content.Server.CartridgeLoader.Cartridges;

public sealed class MedTekCartridgeSystem : EntitySystem
{
    [Dependency] private readonly CartridgeLoaderSystem _cartridgeLoaderSystem = default!;
    [Dependency] private readonly ActionContainerSystem _actionContainerSystem = default!;
    [Dependency] private readonly SharedInteractionSystem _interactionSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MedTekCartridgeComponent, CartridgeAddedEvent>(OnCartridgeAdded);
        SubscribeLocalEvent<MedTekCartridgeComponent, CartridgeRemovedEvent>(OnCartridgeRemoved);
        SubscribeLocalEvent<HealthAnalyzerComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<HealthAnalyzerComponent, MedTekAnalyzePatientEvent>(OnAnalyzePatientAction);
        SubscribeLocalEvent<HealthAnalyzerComponent, InventoryRelayedEvent<GetVerbsEvent<InnateVerb>>>(AddAnalyzePatientVerb);
    }

    private void OnCartridgeAdded(Entity<MedTekCartridgeComponent> ent, ref CartridgeAddedEvent args)
    {
        var healthAnalyzer = EnsureComp<HealthAnalyzerComponent>(args.Loader);
    }

    private void OnCartridgeRemoved(Entity<MedTekCartridgeComponent> ent, ref CartridgeRemovedEvent args)
    {
        // only remove when the program itself is removed
        if (!_cartridgeLoaderSystem.HasProgram<MedTekCartridgeComponent>(args.Loader))
        {
            if (TryComp(args.Loader, out HealthAnalyzerComponent? analyzer))
                _actionContainerSystem.RemoveAction(analyzer.ActionEntity);

            RemComp<HealthAnalyzerComponent>(args.Loader);
        }
    }

    private void OnGetActions(Entity<HealthAnalyzerComponent> ent, ref GetItemActionsEvent args)
    {
        if (!_cartridgeLoaderSystem.HasProgram<MedTekCartridgeComponent>(ent.Owner))
            return;

        args.AddAction(ref ent.Comp.ActionEntity, ent.Comp.Action);
    }

    private void OnAnalyzePatientAction(Entity<HealthAnalyzerComponent> ent, ref MedTekAnalyzePatientEvent args)
    {
        AnalyzePatient(ent, args.Performer, args.Target);
    }

    private void AddAnalyzePatientVerb(Entity<HealthAnalyzerComponent> ent, ref InventoryRelayedEvent<GetVerbsEvent<InnateVerb>> args)
    {
        if (!_cartridgeLoaderSystem.HasProgram<MedTekCartridgeComponent>(ent.Owner)
            || !args.Args.CanInteract
            || !args.Args.CanAccess
            || !HasComp<MobStateComponent>(args.Args.Target))
            return;

        var user = args.Args.User;
        var target = args.Args.Target;

        InnateVerb verb = new()
        {
            Act = () => AnalyzePatient(ent, user, target),
            Text = Loc.GetString("medtek-analyze-patient-verb"),
            IconEntity = GetNetEntity(ent),
            Priority = 2,
        };
        args.Args.Verbs.Add(verb);
    }

    private void AnalyzePatient(Entity<HealthAnalyzerComponent> analyzer, EntityUid user, EntityUid target)
    {
        if (!_cartridgeLoaderSystem.HasProgram<MedTekCartridgeComponent>(analyzer.Owner)
            || !HasComp<MobStateComponent>(target)
            || !TryComp(target, out TransformComponent? targetTransform)
            || !_interactionSystem.InRangeAndAccessible(user, target))
            return;

        _interactionSystem.InteractDoAfter(user, analyzer.Owner, target, targetTransform.Coordinates, canReach: true);
    }
}