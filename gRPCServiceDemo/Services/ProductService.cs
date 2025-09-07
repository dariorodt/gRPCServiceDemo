using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using gRPCServiceDemo.Models;
using gRPCServiceDemo.Data;

namespace gRPCServiceDemo.Services;

public class ProductService : ProductsServiceProto.ProductsServiceProtoBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<ProductService> _logger;

    public ProductService(AppDbContext context, ILogger<ProductService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public static ProductModel MapToProductModel(Product product) =>
        new()
        {
            Id = product.Id.ToString(),
            Name = product.Name,
            Description = product.Description,
            Price = (double)product.Price,
            CreatedAt = product.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            UpdatedAt = product.UpdatedAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            Tags = product.Tags ?? string.Empty
        };

    public static Product MapToProductEntity(ProductModel model) =>
        new()
        {
            Id = Guid.Parse(model.Id),
            Name = model.Name,
            Description = model.Description,
            Price = (decimal)model.Price,
            CreatedAt = DateTime.Parse(model.CreatedAt),
            UpdatedAt = DateTime.Parse(model.UpdatedAt),
            Tags = string.IsNullOrEmpty(model.Tags) ? null : model.Tags
        };

    public override async Task<CreateProductResponse> CreateProduct(CreateProductRequest request, ServerCallContext context)
    {
        try
        {
            if (string.IsNullOrEmpty(request.Name))
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Product name is required."));
            }
            
            if (request.Price < 0)
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, "Product price cannot be negative."));
            }

            // Create a new product entity
            
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                Price = (decimal)request.Price,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                Tags = string.IsNullOrEmpty(request.Tags) ? null : request.Tags
            };

            // Add to database

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Product created with ID: {ProductId}", product.Id);

            // Returs the created product as ProductModel
            return new CreateProductResponse
            {
                IsSuccess = true,
                Message = "Product created successfully.",
                Product = MapToProductModel(product)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetProductById input validation.");

            return new CreateProductResponse
            {
                IsSuccess = false,
                Message = $"Error: {ex.Message}",
                Product = null
            };
        }
    }

    public override async Task<GetProductResponse> GetProduct(GetProductRequest request, ServerCallContext context)
    {
        try
        {
            // VAlidate and parse the Prodct ID
            if (!Guid.TryParse(request.Id, out var productId))
            {
                return new GetProductResponse
                {
                    Success = false,
                    Message = "Invalid product ID format.",
                    Product = null
                };
            }

            // Retrieve the product from the database
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                _logger.LogWarning("Product with ID: {ProductId} not found.", productId);

                return new GetProductResponse
                {
                    Success = false,
                    Message = "Product not found.",
                    Product = null
                };
            }

            _logger.LogInformation("Product with ID: {ProductId} retrieved successfully.", productId);

            return new GetProductResponse
            {
                Success = true,
                Message = "Product retrieved successfully.",
                Product = MapToProductModel(product)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in GetProductById input validation.");
            return new GetProductResponse
            {
                Success = false,
                Message = $"Error: {ex.Message}",
                Product = null
            };
        }
    }

    public override async Task<ListProductsResponse> ListProducts(ListProductsRequest request, ServerCallContext context)
    {
        try
        {
            var pageSize = request.PageSize <= 0 ? 10 : Math.Min(request.PageSize, 100);
            var page = request.Page <= 0 ? 1 : request.Page;
            
            var skip = (page - 1) * pageSize;

            var totalCount = await _context.Products.CountAsync();

            var products = await _context.Products
                .OrderBy(p => p.Name)
                .Skip(skip)
                .Take(pageSize)
                .ToListAsync();

            var response = new ListProductsResponse
            {
                Success = true,
                Message = products.Any()
                    ? $"Retrieved {products.Count} products (Page {page} of {Math.Ceiling((double)totalCount / pageSize)})"
                    : "No products found",
                TotalCount = totalCount
            };

            response.Products.AddRange(products.Select(MapToProductModel));

            _logger.LogInformation("Listed {Count} products for Page {Page} with PageSize {PageSize}.", products.Count, page, pageSize);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in ListProducts.");
            return new ListProductsResponse
            {
                Success = false,
                Message = $"Error: {ex.Message}"
            };
        }
    }

    public override async Task<UpdateProductResponse> UpdateProduct(UpdateProductRequest request, ServerCallContext context)
    {
        try
        {
            if (!Guid.TryParse(request.Id, out var productId))
            {
                return new UpdateProductResponse
                {
                    Success = false,
                    Message = "Invalid product ID format.",
                    Product = null
                };
            }
            var product = await _context.Products.FindAsync(productId);
            if (product == null)
            {
                return new UpdateProductResponse
                {
                    Success = false,
                    Message = "Product not found.",
                    Product = null
                };
            }
            // Update fields
            product.Name = request.Name;
            product.Description = request.Description;
            product.Price = (decimal)request.Price;
            product.UpdatedAt = DateTime.UtcNow;
            product.Tags = string.IsNullOrEmpty(request.Tags) ? null : request.Tags;
            await _context.SaveChangesAsync();
            _logger.LogInformation("Product with ID: {ProductId} updated successfully.", productId);
            return new UpdateProductResponse
            {
                Success = true,
                Message = "Product updated successfully.",
                Product = MapToProductModel(product)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in UpdateProduct.");
            return new UpdateProductResponse
            {
                Success = false,
                Message = $"Error: {ex.Message}",
                Product = null
            };
        }
    }

    public override async Task<DeleteProductResponse> DeleteProduct(DeleteProductRequest request, ServerCallContext context)
    {
        try
        {
            if (!Guid.TryParse(request.Id, out var productId))
            {
                return new DeleteProductResponse
                {
                    Success = false,
                    Message = "Invalid product ID format."
                };
            }

            var product = await _context.Products.FindAsync(productId);
            
            if (product == null)
            {
                return new DeleteProductResponse
                {
                    Success = false,
                    Message = "Product not found."
                };
            }
            
            _context.Products.Remove(product);
            
            await _context.SaveChangesAsync();
            
            _logger.LogInformation("Product with ID: {ProductId} deleted successfully.", productId);
            
            return new DeleteProductResponse
            {
                Success = true,
                Message = "Product deleted successfully."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in DeleteProduct.");
            return new DeleteProductResponse
            {
                Success = false,
                Message = $"Error: {ex.Message}"
            };
        }
    }
}
