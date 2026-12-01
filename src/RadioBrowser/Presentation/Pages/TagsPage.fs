[<AutoOpen>]
module RadioBrowser.TagsPage

open System
open System.Threading
open Microsoft.Extensions.Localization
open Microsoft.FluentUI.AspNetCore.Components
open FSharp.Data.Adaptive
open Fun.Blazor

let arrangeTags (tags: NameAndCountProvider.NameAndCount array) =
    let indexed = tags |> Array.mapi (fun index tag -> index, tag)

    let odds =
        indexed
        |> Array.filter (fun (index, _) -> index % 2 = 1)
        |> Array.map snd
        |> Array.rev

    let evens =
        indexed
        |> Array.filter (fun (index, _) -> index % 2 = 0)
        |> Array.map snd

    Array.append odds evens

let filterTags (searchString: string) (tags: NameAndCountProvider.NameAndCount array) =
    if String.IsNullOrWhiteSpace searchString then
        arrangeTags tags
    else
        tags
        |> Array.filter (fun tag -> tag.Name.ToLower().Contains(searchString.ToLower()))
        |> arrangeTags

let calculateFontSize (minCount: int) (maxCount: int) (count: int) =
    let minSize = 10.0
    let maxSize = 64.0

    if minCount = maxCount then
        minSize
    else
        minSize + (maxSize - minSize) * float (count - minCount) / float (maxCount - minCount)

let invertColor (r, g, b) = 255 - r, 255 - g, 255 - b

let colorToRGBString (r, g, b) = $"rgb({r},{g},{b})"

let tagsPage =
    html.inject
        (fun
            (pageStore: BrowsePageStore,
             listsService: IListsService,
             localizer: IStringLocalizer<SharedResources>,
             hook: IComponentHook) ->
            let store = pageStore.Browse
            let shellStore = pageStore.Shell
            let lifetime = new CancellationTokenSource()
            hook.AddDispose lifetime

            hook.AddFirstAfterRenderTask(fun _ ->
                task {
                    shellStore.HeaderTitle.Publish localizer["Tags"]
                    shellStore.HeaderIcon.Publish(Icons.Regular.Size24.Tag())

                    do!
                        Async.Parallel [ loadCountries (store, listsService); loadTasks (store, listsService) ]
                        |> Async.Ignore
                        |> fun work -> Async.StartAsTask(work, cancellationToken = lifetime.Token)
                })

            fragment {
                adapt {
                    let! tagsState, setTags = store.Tags.WithSetter()
                    let! searchString, setSearchString = cval("").WithSetter()

                    match tagsState with
                    | Loading _ -> loadingState localizer
                    | Failed(tags, m) ->
                        div {
                            style' "text-align:center;color:red;"
                            string (localizer["Fail"]) + ": " + m
                        }
                    | EndOfList tags
                    | Loaded tags ->
                        let filteredTags = filterTags searchString tags

                        let getColor () =
                            let r = Random().Next(150, 255)
                            let g = Random().Next(150, 255)
                            let b = Random().Next(150, 255)
                            r, g, b

                        if tags.Length = 0 then
                            div {
                                style' "text-align:center;"
                                localizer["NoTagsFound"]
                            }
                        else
                            div {
                                style' "margin-bottom:10px;"

                                input {
                                    type' "search"
                                    class' "search-input"
                                    style' "width:330px;"
                                    placeholder (string (localizer["TagName"]))
                                    value searchString
                                    oninput (fun args -> setSearchString (string args.Value))
                                }
                            }

                            if filteredTags.Length = 0 then
                                div {
                                    style' "text-align:center;"
                                    localizer["NoTagsFound"]
                                }
                            else
                                let minCount = filteredTags |> Array.map (fun x -> x.Stationcount) |> Array.min
                                let maxCount = filteredTags |> Array.map (fun x -> x.Stationcount) |> Array.max

                                div {
                                    class' "tags-list"

                                    for tag in filteredTags do
                                        let rColor = getColor ()
                                        let invertedColor = invertColor rColor
                                        let rSize = calculateFontSize minCount maxCount tag.Stationcount
                                        let fSize = Math.Round rSize |> int
                                        let heightSize = rSize + 2.0 * Math.Round(rSize / 5.0) |> int

                                        a {
                                            class' "tag-item"

                                            title'
                                                $"""{tag.Name.ToUpper()} ({localizer["StationsCount"]}: {tag.Stationcount})"""

                                            style'
                                                $"font-size:{fSize}px;color:{colorToRGBString invertedColor};background-color:{colorToRGBString rColor};"

                                            href $"/stationsByTag/{tag.Name}"

                                            span {
                                                style' $"height:{heightSize}px;"
                                                tag.Name.ToUpper()
                                            }
                                        }
                                }
                }
            })
