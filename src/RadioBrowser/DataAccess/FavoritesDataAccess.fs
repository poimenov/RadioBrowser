[<AutoOpen>]
module RadioBrowser.FavoritesDataAccess

open System
open System.Linq
open System.Threading.Tasks
open Microsoft.Extensions.Logging
open LiteDB

type FavoritesDataAccess(logger: ILogger<FavoritesDataAccess>, connectionString: string) =
    let mapper = BsonMapper.Global

    do mapper.Entity<Station>().Id(fun x -> x.Id) |> ignore

    let getFavorites (db: LiteDatabase) =
        let retVal = db.GetCollection<Station> "favorites"
        retVal.EnsureIndex((fun x -> x.Id), true) |> ignore
        retVal

    new(logger) = FavoritesDataAccess(logger, AppSettings.ConnectionString)

    interface IFavoritesDataAccess with
        member _.Add(station: Station) =
            use db = new LiteDatabase(connectionString, mapper)
            let favorites = getFavorites db

            if not (favorites.Exists(fun x -> x.Id = station.Id)) then
                favorites.Insert { station with IsFavorite = true } |> ignore

        member _.Update(stations: Station array) : Task<unit> =
            async {
                use db = new LiteDatabase(connectionString, mapper)
                let favorites = getFavorites db

                stations
                |> Array.iter (fun station ->
                    if favorites.Exists(fun x -> x.Id = station.Id) then
                        let favorite = { station with IsFavorite = true }

                        if not (favorites.Update favorite) then
                            logger.LogError(
                                "Failed to update station {0} with id {1} in favorites.",
                                station.Name,
                                station.Id
                            ))
            }
            |> Async.StartAsTask

        member _.Exists(id: Guid) =
            use db = new LiteDatabase(connectionString, mapper)
            getFavorites(db).Exists(fun x -> x.Id = id)

        member _.GetFavorites(name: string option, parameters: GetStationParameters) =
            try
                use db = new LiteDatabase(connectionString, mapper)

                let favorites =
                    match name with
                    | None -> getFavorites(db).FindAll()
                    | Some name when not (String.IsNullOrWhiteSpace name) ->
                        getFavorites(db)
                            .Find(fun x -> x.Name.ToLower().Contains(name.ToLower()))
                    | Some _ -> getFavorites(db).FindAll()

                let retVal =
                    favorites
                    |> Seq.sortByDescending (fun station -> station.Votes)
                    |> Seq.skip parameters.Offset
                    |> Seq.truncate parameters.Limit
                    |> Seq.toArray

                Ok retVal
            with ex ->
                Error ex.Message

        member _.Remove(id: Guid) =
            use db = new LiteDatabase(connectionString, mapper)

            if not (getFavorites(db).Delete(BsonValue id)) then
                logger.LogError("Failed to remove station with id {0} from favorites.", id)

        member _.IsFavorites(ids: Guid array) =
            use db = new LiteDatabase(connectionString, mapper)
            let favorites = getFavorites db
            let exists (id: Guid, fvs: ILiteCollection<Station>) = fvs.Exists(fun x -> x.Id = id)
            ids |> Array.map (fun id -> id, exists (id, favorites)) |> Map.ofArray

        member _.FavoritesCount() : int =
            use db = new LiteDatabase(connectionString, mapper)
            getFavorites(db).Count()