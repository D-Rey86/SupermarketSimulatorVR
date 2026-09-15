import os
import traceback

import renderdoc as rd


capture_path = os.environ.get(
    "SSVR_CAPTURE_PATH",
    r"C:\Users\Dustin\AppData\Local\Temp\RenderDoc\Supermarket Simulator_2026.08.01_05.36.57_frame9714.rdc",
)
output_path = os.environ.get(
    "SSVR_SUMMARY_PATH",
    r"C:\Projects\SupermarketSimulatorVR\GameReferences\RenderDocCaptures\shelves_summary.txt",
)
log = open(output_path, "w", encoding="utf-8")


def write(value):
    log.write(str(value) + "\n")
    log.flush()


def walk(actions):
    for action in actions:
        yield action
        if action.children:
            yield from walk(action.children)


try:
    rd.InitialiseReplay(rd.GlobalEnvironment(), [])
    capture = rd.OpenCaptureFile()
    status = capture.OpenFile(capture_path, "", None)
    if not bool(status):
        write(f"OpenFile failed: {status}")
    else:
        status, controller = capture.OpenCapture(rd.ReplayOptions(), None)
        if not bool(status):
            write(f"OpenCapture failed: {status}")
        else:
            resources = list(controller.GetResources())
            resource_names = {str(resource.resourceId): resource.name for resource in resources}
            actions = [
                action
                for action in walk(controller.GetRootActions())
                if action.flags & rd.ActionFlags.Drawcall
            ]
            write(f"capture={capture_path}")
            write(f"draws={len(actions)} resources={len(resources)}")

            target_stats = {}
            interesting = []
            previous_targets = None
            for action in actions:
                controller.SetFrameEvent(action.eventId, True)
                state = controller.GetPipelineState()
                outputs = [
                    output.resource
                    for output in state.GetOutputTargets()
                    if str(output.resource) != "ResourceId::0"
                ]
                targets = tuple(str(resource) for resource in outputs)
                for resource in outputs:
                    key = str(resource)
                    stats = target_stats.setdefault(
                        key,
                        {
                            "name": resource_names.get(key, "?"),
                            "draws": 0,
                            "first": action.eventId,
                            "last": action.eventId,
                        },
                    )
                    stats["draws"] += 1
                    stats["last"] = action.eventId

                name = action.GetName(controller.GetStructuredFile())
                target_changed = targets != previous_targets
                previous_targets = targets
                if (
                    target_changed
                    or action.numInstances > 1
                    or "indirect" in name.lower()
                    or "dispatch" in name.lower()
                ):
                    interesting.append(
                        (
                            action.eventId,
                            name,
                            action.numIndices,
                            action.numInstances,
                            targets,
                        )
                    )

            write("TARGETS")
            for key, stats in sorted(
                target_stats.items(), key=lambda item: item[1]["draws"], reverse=True
            ):
                write(
                    f"{key} name={stats['name']} draws={stats['draws']} "
                    f"first={stats['first']} last={stats['last']}"
                )

            write("INTERESTING_DRAWS")
            for event_id, name, indices, instances, targets in interesting:
                write(
                    f"eid={event_id} idx={indices} inst={instances} "
                    f"targets={targets} name={name}"
                )

            controller.Shutdown()
    capture.Shutdown()
    rd.ShutdownReplay()
except Exception:
    write(traceback.format_exc())
finally:
    log.close()
    os._exit(0)
